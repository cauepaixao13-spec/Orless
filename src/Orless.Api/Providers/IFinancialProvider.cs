namespace Orless.Api.Providers;

/// <summary>
/// Contrato único para provedores de dados financeiros (Open Finance). O restante do sistema só conhece esta
/// interface: trocar ou adicionar um provedor não exige alterar o motor de risco, as conexões nem o frontend.
/// Nenhum provedor real está implementado: depende de contrato com instituição habilitada (ver docs/OPEN_FINANCE.md).
/// </summary>
public interface IFinancialProvider
{
    string Code { get; }
    string DisplayName { get; }

    /// <summary>true = dados simulados para demonstração; a interface do produto deve identificá-los como tal.</summary>
    bool IsDemo { get; }

    Task<ProviderResult<IReadOnlyList<ProviderInstitution>>> ListInstitutionsAsync(CancellationToken ct);
    Task<ProviderResult<ConsentGrant>> CreateConsentAsync(ConsentRequest request, CancellationToken ct);
    Task<ProviderResult<ConsentInfo>> GetConsentAsync(string externalConsentId, CancellationToken ct);
    Task<ProviderResult<bool>> RevokeConsentAsync(string externalConsentId, CancellationToken ct);
    Task<ProviderResult<IReadOnlyList<ProviderAccount>>> ListAccountsAsync(string externalConsentId, CancellationToken ct);
    Task<ProviderResult<IReadOnlyList<ProviderTransaction>>> GetTransactionsAsync(
        string externalConsentId, string externalAccountId, DateTime fromUtc, DateTime toUtc, CancellationToken ct);
}

public sealed class FinancialProviderRegistry(IEnumerable<IFinancialProvider> providers)
{
    private readonly Dictionary<string, IFinancialProvider> _providers =
        providers.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<IFinancialProvider> All => _providers.Values;

    public IFinancialProvider? Find(string code) => _providers.GetValueOrDefault(code);
}
