using Orless.Api.Domain;

namespace Orless.Api.Providers;

/// <summary>
/// PROVEDOR SIMULADO PARA DEMONSTRAÇÃO. Não se conecta a nenhum banco, não usa credenciais reais e todos os
/// dados que produz são fictícios e determinísticos (a mesma conta e o mesmo dia geram sempre as mesmas
/// transações). Serve para exercitar conexão, consentimento, sincronização, expiração e falhas.
/// </summary>
public sealed class DemoFinancialProvider(TimeProvider clock) : IFinancialProvider
{
    public const string ProviderCode = "demo";
    public const string BankBlue = "demo-banco-azul";
    public const string FintechGreen = "demo-fintech-verde";
    public const string ShortConsent = "demo-consentimento-curto";
    public const string Unavailable = "demo-indisponivel";

    public string Code => ProviderCode;
    public string DisplayName => "Demonstração (dados simulados)";
    public bool IsDemo => true;

    private static readonly ProviderInstitution[] Institutions =
    [
        new(BankBlue, "Banco Azul (DEMONSTRAÇÃO)", true),
        new(FintechGreen, "Fintech Verde (DEMONSTRAÇÃO)", true),
        new(ShortConsent, "Banco Azul, consentimento de 2 min (DEMONSTRAÇÃO)", true),
        new(Unavailable, "Banco Indisponível (DEMONSTRAÇÃO: simula falha do provedor)", true)
    ];

    public Task<ProviderResult<IReadOnlyList<ProviderInstitution>>> ListInstitutionsAsync(CancellationToken ct) =>
        Task.FromResult(ProviderResult<IReadOnlyList<ProviderInstitution>>.Success(Institutions));

    public Task<ProviderResult<ConsentGrant>> CreateConsentAsync(ConsentRequest request, CancellationToken ct)
    {
        if (request.InstitutionCode == Unavailable)
            return Task.FromResult(ProviderResult<ConsentGrant>.Fail(ProviderFailure.Unavailable,
                "Provedor indisponível no momento (falha simulada)."));

        if (Institutions.All(i => i.Code != request.InstitutionCode))
            return Task.FromResult(ProviderResult<ConsentGrant>.Fail(ProviderFailure.Unknown, "Instituição desconhecida."));

        var now = clock.GetUtcNow().UtcDateTime;
        var expires = request.InstitutionCode == ShortConsent ? now.AddMinutes(2) : now.AddDays(90);
        var permissions = request.Permissions.Where(Permissions.All.Contains).Distinct().ToList();
        if (permissions.Count == 0) permissions = [.. Permissions.All];

        return Task.FromResult(ProviderResult<ConsentGrant>.Success(
            new ConsentGrant($"demo-{Guid.NewGuid():N}", expires, permissions)));
    }

    public Task<ProviderResult<ConsentInfo>> GetConsentAsync(string externalConsentId, CancellationToken ct) =>
        Task.FromResult(ProviderResult<ConsentInfo>.Success(
            new ConsentInfo(externalConsentId, ConsentState.Authorized, clock.GetUtcNow().UtcDateTime.AddDays(1))));

    public Task<ProviderResult<bool>> RevokeConsentAsync(string externalConsentId, CancellationToken ct) =>
        Task.FromResult(ProviderResult<bool>.Success(true));

    public Task<ProviderResult<IReadOnlyList<ProviderAccount>>> ListAccountsAsync(string externalConsentId, CancellationToken ct)
    {
        IReadOnlyList<ProviderAccount> accounts =
        [
            new($"{externalConsentId}-cc", "Conta corrente (simulada)", AccountType.CheckingAccount, null),
            new($"{externalConsentId}-cartao", "Cartão de crédito (simulado)", AccountType.CreditCard, null)
        ];
        return Task.FromResult(ProviderResult<IReadOnlyList<ProviderAccount>>.Success(accounts));
    }

    public Task<ProviderResult<IReadOnlyList<ProviderTransaction>>> GetTransactionsAsync(
        string externalConsentId, string externalAccountId, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var limit = clock.GetUtcNow().UtcDateTime;
        var upper = toUtc < limit ? toUtc : limit;
        var list = Generate(externalAccountId, fromUtc, upper)
            .Where(t => t.OccurredAt >= fromUtc && t.OccurredAt <= upper)
            .ToList();
        return Task.FromResult(ProviderResult<IReadOnlyList<ProviderTransaction>>.Success(list));
    }

    private static readonly (string Name, int Lo, int Hi)[] Normal =
    [
        ("MERCADO CENTRAL", 40, 260), ("SUPERMERCADO BAHIA", 30, 220), ("UBER TRIP", 9, 42), ("FARMACIA POPULAR", 15, 90),
        ("RESTAURANTE SABOR CASEIRO", 25, 75), ("POSTO IPIRANGA", 80, 250), ("PADARIA PAO QUENTE", 6, 35), ("LIVRARIA CULTURA", 35, 140)
    ];

    private static IEnumerable<ProviderTransaction> Generate(string accountId, DateTime from, DateTime to)
    {
        var seed = Fnv1a(accountId);
        var epoch = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var counter = 0;

        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            var dayNumber = (int)(day - epoch).TotalDays;
            var rng = new Random(unchecked((int)seed + dayNumber * 7919));

            var count = rng.Next(0, 3);
            for (var i = 0; i < count; i++)
            {
                var m = Normal[rng.Next(Normal.Length)];
                var amount = Math.Round(m.Lo + rng.NextDouble() * (m.Hi - m.Lo), 2);
                var when = day.AddHours(8 + rng.Next(0, 14)).AddMinutes(rng.Next(0, 60));
                yield return Tx(accountId, ref counter, when, m.Name, -(decimal)amount);
            }

            if ((dayNumber + (int)(seed % 19)) % 19 == 0)
                yield return Tx(accountId, ref counter, day.AddHours(2).AddMinutes(47), "ELETRONICOS GLOBAL SHOP", -(decimal)Math.Round(3200 + rng.NextDouble() * 1700, 2));

            if ((dayNumber + (int)(seed % 23)) % 23 == 0)
                foreach (var minute in new[] { 10, 11, 13, 14, 16 })
                    yield return Tx(accountId, ref counter, day.AddHours(23).AddMinutes(minute), "PAYSVC TESTE", -1m);

            if ((dayNumber + (int)(seed % 29)) % 29 == 0)
                yield return Tx(accountId, ref counter, day.AddHours(14).AddMinutes(20), "PIX ENVIADO CARLOS M LIMA", -(decimal)Math.Round(1500 + rng.NextDouble() * 800, 2));
        }
    }

    private static ProviderTransaction Tx(string accountId, ref int counter, DateTime when, string description, decimal amount) =>
        new($"{accountId}:{when:yyyyMMddHHmm}:{counter++}", DateTime.SpecifyKind(when, DateTimeKind.Utc), description, amount, true);

    /// <summary>Hash estável (string.GetHashCode muda a cada execução).</summary>
    private static uint Fnv1a(string text)
    {
        var hash = 2166136261u;
        foreach (var c in text) hash = unchecked((hash ^ c) * 16777619u);
        return hash;
    }
}
