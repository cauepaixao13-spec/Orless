using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orless.Api.Risk;

/// <summary>
/// Acompanha cobranças recorrentes por estabelecimento (hash). O valor em reais só é guardado depois que o mesmo
/// valor se repete (assinatura); antes disso, existe apenas um token com hash, que permite reconhecer a repetição
/// sem armazenar o valor de uma compra isolada.
/// </summary>
public sealed class RecurringInfo
{
    public decimal LastAmount { get; set; }
    public int SameAmountCount { get; set; }
    public string AmountToken { get; set; } = string.Empty;
}

public sealed class DayAggregate
{
    public string Date { get; set; } = string.Empty;
    public int Debits { get; set; }
    public decimal Outflow { get; set; }
}

/// <summary>
/// Perfil comportamental AGREGADO de uma conta. Substitui o histórico bruto de transações:
/// guarda contagens, histogramas e hashes, nunca descrição, data ou valor individual de uma compra.
/// Mesmo assim é dado derivado ligado a uma pessoa e deve ser tratado como dado pessoal.
/// </summary>
public sealed class BehaviorProfile
{
    public const int Buckets = 32;
    public const int MaxKnownMerchants = 500;
    public const int MaxRecurring = 200;
    public const int MaxDailyDays = 60;
    private const double Base = 1.5;

    public int DebitCount { get; set; }
    public int[] AmountHistogram { get; set; } = new int[Buckets];
    public int[] HourHistogram { get; set; } = new int[24];
    public int InternationalCount { get; set; }
    public HashSet<string> KnownMerchants { get; set; } = new();
    public Dictionary<string, RecurringInfo> Recurring { get; set; } = new();
    public List<DayAggregate> Daily { get; set; } = new();

    /// <summary>Data da transação mais recente já absorvida. Evita contar duas vezes ao reimportar.</summary>
    public DateTime? Watermark { get; set; }

    /// <summary>Saídas com horário conhecido (extratos só com data não entram).</summary>
    [JsonIgnore]
    public int TimedDebits => HourHistogram.Sum();

    public decimal NightShare => TimedDebits == 0 ? 0m : (decimal)(HourHistogram[0] + HourHistogram[1] + HourHistogram[2] + HourHistogram[3] + HourHistogram[4]) / TimedDebits;

    public decimal InternationalShare => DebitCount == 0 ? 0m : (decimal)InternationalCount / DebitCount;

    public static BehaviorProfile FromBatch(IEnumerable<Tx> batch, string salt)
    {
        var profile = new BehaviorProfile();
        profile.Absorb(batch, salt);
        return profile;
    }

    /// <summary>Incorpora um lote ao perfil (somente saídas entram nos agregados). O lote não é guardado.</summary>
    public void Absorb(IEnumerable<Tx> batch, string salt)
    {
        foreach (var t in batch.OrderBy(t => t.OccurredAt).ThenBy(t => t.Description, StringComparer.Ordinal).ThenBy(t => t.Amount))
        {
            if (Watermark is null || t.OccurredAt > Watermark) Watermark = t.OccurredAt;
            if (t.Amount >= 0) continue;

            var amount = -t.Amount;
            var hash = MerchantKey.Hash(MerchantKey.Normalize(t.Description), salt);

            DebitCount++;
            AmountHistogram[BucketOf(amount)]++;
            if (t.HasTime) HourHistogram[t.OccurredAt.Hour]++;
            if (MerchantKey.IsInternationalHint(t.Description)) InternationalCount++;
            if (KnownMerchants.Count < MaxKnownMerchants) KnownMerchants.Add(hash);
            UpdateRecurring(Recurring, hash, amount, MaxRecurring, salt);
            AddDaily(t.OccurredAt, amount);
        }
        TrimDaily();
    }

    public static void UpdateRecurring(Dictionary<string, RecurringInfo> map, string merchantHash, decimal amount, int max, string salt)
    {
        var token = MerchantKey.Hash(amount.ToString("0.00", CultureInfo.InvariantCulture), salt + merchantHash);
        if (map.TryGetValue(merchantHash, out var info))
        {
            if (info.AmountToken == token)
            {
                info.SameAmountCount++;
                if (info.SameAmountCount >= 2) info.LastAmount = amount;
            }
            else
            {
                info.AmountToken = token;
                info.SameAmountCount = 1;
                info.LastAmount = 0m;
            }
        }
        else if (map.Count < max)
        {
            map[merchantHash] = new RecurringInfo { AmountToken = token, SameAmountCount = 1 };
        }
    }

    /// <summary>Quantil aproximado (0 a 1) a partir do histograma em escala logarítmica.</summary>
    public decimal Quantile(double p)
    {
        var total = AmountHistogram.Sum();
        if (total == 0) return 0m;

        var target = p * total;
        double cumulative = 0;
        for (var i = 0; i < AmountHistogram.Length; i++)
        {
            var count = AmountHistogram[i];
            if (count == 0) continue;
            if (cumulative + count >= target)
            {
                var lower = i == 0 ? 0.0 : Math.Pow(Base, i - 1);
                var upper = i == 0 ? 1.0 : Math.Pow(Base, i);
                var fraction = (target - cumulative) / count;
                return Math.Round((decimal)(lower + (upper - lower) * Math.Clamp(fraction, 0, 1)), 2);
            }
            cumulative += count;
        }
        return Math.Round((decimal)Math.Pow(Base, AmountHistogram.Length - 1), 2);
    }

    private static int BucketOf(decimal amount)
    {
        if (amount < 1m) return 0;
        var index = 1 + (int)Math.Floor(Math.Log((double)amount) / Math.Log(Base));
        return Math.Clamp(index, 1, Buckets - 1);
    }

    private void AddDaily(DateTime when, decimal amount)
    {
        var key = when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var day = Daily.FirstOrDefault(d => d.Date == key);
        if (day is null) { day = new DayAggregate { Date = key }; Daily.Add(day); }
        day.Debits++;
        day.Outflow += amount;
    }

    private void TrimDaily()
    {
        if (Daily.Count <= MaxDailyDays) return;
        Daily = Daily.OrderBy(d => d.Date, StringComparer.Ordinal).TakeLast(MaxDailyDays).ToList();
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public string Serialize() => JsonSerializer.Serialize(this, Json);

    public static BehaviorProfile Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new BehaviorProfile();
        try
        {
            var profile = JsonSerializer.Deserialize<BehaviorProfile>(json, Json) ?? new BehaviorProfile();
            if (profile.AmountHistogram.Length != Buckets) profile.AmountHistogram = new int[Buckets];
            if (profile.HourHistogram.Length != 24) profile.HourHistogram = new int[24];
            return profile;
        }
        catch (JsonException)
        {
            return new BehaviorProfile();
        }
    }
}
