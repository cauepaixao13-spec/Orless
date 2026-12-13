using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts")]
public class AccountsController(AppDbContext db) : ControllerBase
{
    private const int MaxAccountsPerUser = 10;

    /// <summary>Lista as contas/cartões do usuário autenticado.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> List(CancellationToken ct)
    {
        var userId = User.GetUserId();

        var items = await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Name)
            .Select(a => new AccountResponse(a.Id, a.Name, a.InstitutionName, a.Last4, a.Type, a.CreatedAt, a.Transactions.Count))
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>Detalha uma conta. Contas de outros usuários respondem 404.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountResponse>> Get(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();

        var account = await db.Accounts.AsNoTracking()
            .Where(a => a.Id == id && a.UserId == userId)
            .Select(a => new AccountResponse(a.Id, a.Name, a.InstitutionName, a.Last4, a.Type, a.CreatedAt, a.Transactions.Count))
            .FirstOrDefaultAsync(ct);

        return account is null ? NotFound() : Ok(account);
    }

    /// <summary>Cadastra uma conta ou cartão (somente nome, instituição e 4 últimos dígitos).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateAccountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();

        if (await db.Accounts.CountAsync(a => a.UserId == userId, ct) >= MaxAccountsPerUser)
            return Conflict(new ProblemDetails { Title = $"Limite de {MaxAccountsPerUser} contas atingido.", Status = 409 });

        var account = new FinancialAccount
        {
            UserId = userId,
            Name = request.Name.Trim(),
            InstitutionName = request.InstitutionName.Trim(),
            Last4 = request.Last4,
            Type = request.Type
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);

        var response = new AccountResponse(account.Id, account.Name, account.InstitutionName,
            account.Last4, account.Type, account.CreatedAt, 0);

        return CreatedAtAction(nameof(Get), new { id = account.Id }, response);
    }

    /// <summary>Remove a conta e todas as suas transações.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var deleted = await db.Accounts.Where(a => a.Id == id && a.UserId == userId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? NotFound() : NoContent();
    }
}
