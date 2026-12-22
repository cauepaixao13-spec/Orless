using Orless.Api.Domain;

namespace Orless.Api.Risk;

/// <summary>Transação normalizada, usada somente em memória. Valor negativo = saída.</summary>
/// <param name="HasTime">False quando o extrato só informa a data; as regras de horário e de intervalo são ignoradas.</param>
public record Tx(DateTime OccurredAt, string Description, decimal Amount, bool HasTime = true);

public record RiskReason(string RuleCode, int Points, string Message);

public record RiskFinding(
    string Fingerprint, DateTime OccurredAt, string MerchantLabel, string MerchantHash, decimal Amount,
    int Score, RiskLevel Level, AlertClass Classification, string Title, string Explanation,
    int RelatedCount, IReadOnlyList<RiskReason> Reasons);

public static class RuleCodes
{
    public const string ValorAtipico = "VALOR_ATIPICO";
    public const string HorarioIncomum = "HORARIO_INCOMUM";
    public const string Rajada = "RAJADA";
    public const string TesteDeCartao = "TESTE_DE_CARTAO";
    public const string CobrancaRepetida = "COBRANCA_REPETIDA";
    public const string PossivelInternacional = "POSSIVEL_INTERNACIONAL";
    public const string NovoEstabelecimento = "NOVO_ESTABELECIMENTO";
    public const string TransferenciaNovoDestino = "TRANSFERENCIA_NOVO_DESTINO";
    public const string ReajusteRecorrente = "REAJUSTE_RECORRENTE";
    public const string EstabelecimentoReconhecido = "ESTABELECIMENTO_RECONHECIDO";
}
