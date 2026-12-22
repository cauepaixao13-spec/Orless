using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Orless.Api.Auth;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens, AuditService audit) : ControllerBase
{
    // Verificação "fantasma" quando o e-mail não existe, para não revelar contas pelo tempo de resposta.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

    /// <summary>Cadastra um novo usuário e já devolve um token.</summary>
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return Conflict(new ProblemDetails { Title = "E-mail já cadastrado.", Status = 409 });

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
        };

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dois cadastros simultâneos com o mesmo e-mail: o índice único barra o segundo.
            return Conflict(new ProblemDetails { Title = "E-mail já cadastrado.", Status = 409 });
        }
        await audit.WriteAsync(user.Id, AuditEvents.Register, ct: ct);

        var (token, expires) = tokens.Create(user);
        return StatusCode(StatusCodes.Status201Created, new AuthResponse(token, expires, user.Name, user.Email));
    }

    /// <summary>Autentica o usuário. Após 5 falhas em 15 minutos para o mesmo e-mail, bloqueia temporariamente (429).</summary>
    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var actor = AuditService.ActorKeyFor(email);

        if (await audit.IsLockedOutAsync(actor, ct))
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new ProblemDetails { Title = "Muitas tentativas de login. Aguarde 15 minutos e tente novamente.", Status = 429 });

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        var valid = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);

        if (user is null || !valid)
        {
            await audit.WriteAsync(user?.Id, AuditEvents.LoginFailure, actorKey: actor, ct: ct);
            return Unauthorized(new ProblemDetails { Title = "Credenciais inválidas.", Status = 401 });
        }

        await audit.WriteAsync(user.Id, AuditEvents.LoginSuccess, actorKey: actor, ct: ct);
        var (token, expires) = tokens.Create(user);
        return Ok(new AuthResponse(token, expires, user.Name, user.Email));
    }

    /// <summary>Retorna os dados do usuário autenticado.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(MeResponse), StatusCodes.Status200OK)]
    public IActionResult Me()
    {
        var id = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var email = User.FindFirstValue("email") ?? User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var name = User.FindFirstValue("name") ?? User.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
        return Ok(new MeResponse(id, name, email));
    }

    /// <summary>Troca a senha. Tokens já emitidos continuam válidos até expirar (ver docs/SEGURANCA.md).</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            return BadRequest(new ProblemDetails { Title = "A senha atual não confere.", Status = 400 });
        if (request.CurrentPassword == request.NewPassword)
            return BadRequest(new ProblemDetails { Title = "A nova senha deve ser diferente da atual.", Status = 400 });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(user.Id, AuditEvents.PasswordChanged, ct: ct);
        return NoContent();
    }
}
