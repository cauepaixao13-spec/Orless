using Orless.Api.Providers;
using Orless.Api.Risk;

namespace Orless.Tests;

public class ProviderTests
{
    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static DemoFinancialProvider Demo() => new(new FixedTime(Now));

    [Fact]
    public void Demo_provider_is_clearly_identified_as_simulated()
    {
        var p = Demo();
        Assert.True(p.IsDemo);
        Assert.Contains("simulados", p.DisplayName);
        Assert.All(p.ListInstitutionsAsync(default).Result.Value!, i => Assert.Contains("DEMONSTRAÇÃO", i.Name));
    }

    [Fact]
    public void Unavailable_institution_fails_with_a_clear_failure_category()
    {
        var r = Demo().CreateConsentAsync(new ConsentRequest(Guid.NewGuid(), DemoFinancialProvider.Unavailable, []), default).Result;
        Assert.False(r.Ok);
        Assert.Equal(ProviderFailure.Unavailable, r.Failure);
    }

    [Fact]
    public void Unknown_institution_is_rejected()
    {
        var r = Demo().CreateConsentAsync(new ConsentRequest(Guid.NewGuid(), "banco-real", []), default).Result;
        Assert.Equal(ProviderFailure.Unknown, r.Failure);
    }

    [Fact]
    public void Consent_expiry_depends_on_the_institution_and_permissions_are_filtered()
    {
        var p = Demo();
        var normal = p.CreateConsentAsync(new ConsentRequest(Guid.NewGuid(), DemoFinancialProvider.BankBlue, ["TRANSACTIONS_READ", "PAYMENTS_WRITE"]), default).Result.Value!;
        var shortLived = p.CreateConsentAsync(new ConsentRequest(Guid.NewGuid(), DemoFinancialProvider.ShortConsent, []), default).Result.Value!;

        Assert.Equal(Now.AddDays(90), normal.ExpiresAtUtc);
        Assert.Equal(Now.AddMinutes(2), shortLived.ExpiresAtUtc);
        Assert.Equal(["TRANSACTIONS_READ"], normal.Permissions.ToArray());
        Assert.Equal(Permissions.All.Length, shortLived.Permissions.Count);
    }

    [Fact]
    public void Demo_transactions_are_deterministic_simulated_and_never_in_the_future()
    {
        var p = Demo();
        var a = p.GetTransactionsAsync("c", "acc-cartao", Now.AddDays(-60), Now, default).Result.Value!;
        var b = p.GetTransactionsAsync("c", "acc-cartao", Now.AddDays(-60), Now, default).Result.Value!;

        Assert.Equal(a.Select(t => (t.OccurredAt, t.Description, t.Amount)), b.Select(t => (t.OccurredAt, t.Description, t.Amount)));
        Assert.NotEmpty(a);
        Assert.All(a, t => { Assert.True(t.Simulated); Assert.True(t.OccurredAt <= Now); });
    }

    [Fact]
    public void Demo_data_flows_through_the_engine_and_produces_explainable_alerts()
    {
        var p = Demo();
        var raw = p.GetTransactionsAsync("c", "acc-cartao", Now.AddDays(-180), Now, default).Result.Value!;
        var batch = raw.Select(ProviderNormalizer.ToTx).Where(t => t is not null).Select(t => t!).ToList();

        var findings = RiskEngine.AnalyzeHistorical(batch, "acc-cartao");

        Assert.NotEmpty(findings);
        Assert.All(findings, f => { Assert.NotEmpty(f.Reasons); Assert.False(string.IsNullOrWhiteSpace(f.Explanation)); });
    }

    [Fact]
    public void Normalizer_drops_zero_amounts_fixes_kind_and_trims()
    {
        Assert.Null(ProviderNormalizer.ToTx(new ProviderTransaction("1", Now, "X", 0m, true)));

        var tx = ProviderNormalizer.ToTx(new ProviderTransaction("2", DateTime.SpecifyKind(Now, DateTimeKind.Unspecified), "  LOJA  ", -10.005m, true))!;
        Assert.Equal(DateTimeKind.Utc, tx.OccurredAt.Kind);
        Assert.Equal("LOJA", tx.Description);
        Assert.Equal(-10.01m, tx.Amount);
    }

    [Fact]
    public void Registry_finds_providers_case_insensitively()
    {
        var registry = new FinancialProviderRegistry([Demo()]);
        Assert.NotNull(registry.Find("DEMO"));
        Assert.Null(registry.Find("pluggy"));
    }
}
