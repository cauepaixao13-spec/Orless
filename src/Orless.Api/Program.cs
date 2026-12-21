using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Orless.Api.Auth;
using Orless.Api.Data;
using Orless.Api.Infrastructure;
using Orless.Api.Providers;
using Orless.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Plataformas de nuvem informam a porta pela variável PORT.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ---------- Proxy reverso ----------
// Em plataformas como Render/Cloudflare o IP do cliente chega no cabeçalho X-Forwarded-For. Sem isso, os limites por IP
// seriam compartilhados por todos os usuários (o IP visto seria o do proxy). Confiamos no proxy porque a API só é
// alcançável por ele nessas plataformas; em outra hospedagem, restrinja KnownProxies.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
});

// ---------- Banco de dados (PostgreSQL) ----------
var connectionString = ConnectionStringHelper.Resolve(
    builder.Configuration.GetConnectionString("DefaultConnection"),
    builder.Configuration.GetValue<bool>("Database:TrustServerCertificate"));
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// ---------- JWT ----------
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key ausente ou curta demais (mínimo de 32 caracteres). Defina a variável Jwt__Key.");

builder.Services.AddSingleton(jwt);
builder.Services.AddScoped<TokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// ---------- CORS (lista explícita de origens) ----------
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// ---------- Limites de requisição ----------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    static RateLimitPartition<string> Fixed(HttpContext ctx, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1) });

    options.AddPolicy("auth", ctx => Fixed(ctx, 10));    // login, cadastro, troca de senha, exclusão de conta
    options.AddPolicy("heavy", ctx => Fixed(ctx, 20));   // importação, sincronização, exportação
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => Fixed(ctx, 300));
});

// ---------- Retenção, auditoria, análise e provedores ----------
var retention = builder.Configuration.GetSection("Retention").Get<RetentionOptions>() ?? new RetentionOptions();
builder.Services.AddSingleton(retention);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<AnalysisService>();
builder.Services.AddScoped<ConnectionService>();
builder.Services.AddHostedService<RetentionService>();

// Provedor SIMULADO (demonstração). Nenhum provedor real está implementado: ver docs/OPEN_FINANCE.md.
if (builder.Configuration.GetValue("Providers:Demo:Enabled", true))
    builder.Services.AddSingleton<IFinancialProvider, DemoFinancialProvider>();
builder.Services.AddSingleton<FinancialProviderRegistry>();

// ---------- API, Swagger e erros ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ORLESS API",
        Version = "v2",
        Description = "Monitoramento inteligente de movimentações financeiras, com privacidade por design. Provedor Open Finance: apenas simulado."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Informe apenas o token JWT (o Swagger adiciona o prefixo Bearer)."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    // Migra em segundo plano, depois que a porta já está aberta: a plataforma (Render) exige a porta respondendo
    // logo no início e não pode esperar a migração do banco. Falhas ficam registradas no log.
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
            logger.LogInformation("Migrations aplicadas.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao aplicar migrations.");
        }
    }));
}

app.UseForwardedHeaders();

// ---------- Cabeçalhos de segurança ----------
app.Use(async (ctx, next) =>
{
    var headers = ctx.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    if (ctx.Request.Path.StartsWithSegments("/api"))
    {
        headers["Cache-Control"] = "no-store";                                  // respostas financeiras não devem ser cacheadas
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    }
    if (!app.Environment.IsDevelopment())
        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

    await next();
});

app.UseExceptionHandler();

if (app.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI();   // ligado para avaliação; desligue em produção real com Swagger__Enabled=false
    app.MapGet("/", () => Results.Redirect("/swagger"));
}

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
