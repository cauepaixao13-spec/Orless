using Orless.Api.Risk;

namespace Orless.Tests;

public class BehaviorProfileTests
{
    private static readonly DateTime Start = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    private static List<Tx> Sample(int n = 100) =>
        Enumerable.Range(0, n).Select(i => new Tx(Start.AddDays(i % 40), "MERCADO CENTRAL", -(10 + i))).ToList();

    [Fact]
    public void Quantiles_are_ordered_and_in_a_sensible_range()
    {
        var profile = BehaviorProfile.FromBatch(Sample(), "s");

        var q1 = profile.Quantile(0.25);
        var median = profile.Quantile(0.5);
        var q3 = profile.Quantile(0.75);

        Assert.True(q1 < median && median < q3);
        Assert.True(q1 is > 25 and < 55);
        Assert.True(q3 is > 70 and < 115);
    }

    [Fact]
    public void Only_debits_count_and_watermark_tracks_the_latest_transaction()
    {
        var profile = new BehaviorProfile();
        profile.Absorb([new Tx(Start, "LOJA", -10m), new Tx(Start.AddDays(3), "SALARIO", 5000m)], "s");

        Assert.Equal(1, profile.DebitCount);
        Assert.Equal(Start.AddDays(3), profile.Watermark);
    }

    [Fact]
    public void Serialization_round_trip_preserves_the_aggregates()
    {
        var profile = BehaviorProfile.FromBatch(Sample(), "s");

        var copy = BehaviorProfile.Deserialize(profile.Serialize());

        Assert.Equal(profile.DebitCount, copy.DebitCount);
        Assert.Equal(profile.AmountHistogram, copy.AmountHistogram);
        Assert.Equal(profile.KnownMerchants, copy.KnownMerchants);
        Assert.Equal(profile.Watermark, copy.Watermark);
    }

    [Fact]
    public void Serialized_profile_contains_no_merchant_names_descriptions_or_raw_transactions()
    {
        var batch = new List<Tx>
        {
            new(Start, "MERCADO CENTRAL FILIAL 12", -43.21m),
            new(Start.AddHours(1), "PIX ENVIADO MARIA SOUZA", -99.99m),
            new(Start.AddHours(2), "FARMACIA POPULAR", -17.50m)
        };

        var json = BehaviorProfile.FromBatch(batch, "s").Serialize().ToUpperInvariant();

        Assert.DoesNotContain("MERCADO", json);
        Assert.DoesNotContain("MARIA", json);
        Assert.DoesNotContain("FARMACIA", json);
        Assert.DoesNotContain("43.21", json);
        Assert.DoesNotContain("PIX", json);
    }

    [Fact]
    public void Recurring_price_is_only_stored_after_the_same_amount_repeats()
    {
        var once = BehaviorProfile.FromBatch([new Tx(Start, "NETFLIX.COM", -39.90m)], "s");
        var twice = BehaviorProfile.FromBatch([new Tx(Start, "NETFLIX.COM", -39.90m), new Tx(Start.AddDays(30), "NETFLIX.COM", -39.90m)], "s");

        Assert.All(once.Recurring.Values, r => Assert.Equal(0m, r.LastAmount));
        Assert.Contains(twice.Recurring.Values, r => r.LastAmount == 39.90m && r.SameAmountCount == 2);
    }

    [Fact]
    public void Merchant_hash_depends_on_the_account_salt()
    {
        var key = MerchantKey.Normalize("MERCADO CENTRAL");
        Assert.NotEqual(MerchantKey.Hash(key, "conta-a"), MerchantKey.Hash(key, "conta-b"));
    }

    [Fact]
    public void Corrupted_json_falls_back_to_an_empty_profile()
    {
        Assert.Equal(0, BehaviorProfile.Deserialize("{ isto nao e json").DebitCount);
        Assert.Equal(0, BehaviorProfile.Deserialize(null).DebitCount);
    }

    [Fact]
    public void Daily_aggregates_are_capped()
    {
        var batch = Enumerable.Range(0, 100).Select(i => new Tx(Start.AddDays(i), "LOJA", -10m)).ToList();
        var profile = BehaviorProfile.FromBatch(batch, "s");
        Assert.Equal(BehaviorProfile.MaxDailyDays, profile.Daily.Count);
    }
}

public class MerchantKeyTests
{
    [Theory]
    [InlineData("UBER *TRIP 1234", "UBER TRIP")]
    [InlineData("Padaria Pão Quente", "PADARIA PAO QUENTE")]
    [InlineData("NETFLIX.COM", "NETFLIX COM")]
    [InlineData("12345", "DESCONHECIDO")]
    public void Normalize_produces_a_stable_key(string input, string expected) =>
        Assert.Equal(expected, MerchantKey.Normalize(input));

    [Theory]
    [InlineData("PIX ENVIADO JOAO SILVA", true)]
    [InlineData("TED ENVIADA", true)]
    [InlineData("PIX RECEBIDO JOAO", false)]
    [InlineData("MERCADO CENTRAL", false)]
    public void Transfer_detection(string key, bool expected) => Assert.Equal(expected, MerchantKey.IsTransferLike(key));
}
