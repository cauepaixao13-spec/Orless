using Orless.Api.Contracts;
using Orless.Api.Risk;

namespace Orless.Api.Services;

/// <summary>Conteúdo educativo estático. Não substitui orientação do banco ou do emissor do cartão.</summary>
public static class SecurityGuidance
{
    public const string Notice =
        "O OR- aponta indícios em movimentações; um alerta não confirma fraude. " +
        "A confirmação e a contestação são feitas com o seu banco ou o emissor do cartão. " +
        "Prazos e regras variam: confirme com a instituição.";

    public static GuidanceResponse General() =>
        new("Não reconheci uma compra: o que fazer", Notice, BaseSteps());

    public static GuidanceResponse ForAlert(IEnumerable<string> ruleCodes)
    {
        var steps = new List<GuidanceStep>();
        var codes = ruleCodes.ToHashSet();

        if (codes.Contains(RuleCodes.TesteDeCartao))
            steps.Add(new GuidanceStep("Bloqueie o cartão agora",
                "Uma sequência de compras de valor muito baixo pode indicar teste de um cartão com dados em risco. " +
                "Bloqueie ou cancele o cartão pelo app ou pelo telefone oficial e peça um novo."));

        if (codes.Contains(RuleCodes.CobrancaRepetida))
            steps.Add(new GuidanceStep("Verifique se a cobrança foi duplicada",
                "Pode ser erro do estabelecimento. Peça o estorno a ele e, se não resolver, conteste com o banco."));

        if (codes.Contains(RuleCodes.PossivelInternacional))
            steps.Add(new GuidanceStep("Revise o uso internacional do cartão",
                "Se você não usa o cartão no exterior ou em lojas estrangeiras, veja no app do banco se há opção " +
                "de desativar compras internacionais."));

        steps.AddRange(BaseSteps());
        return new GuidanceResponse("Orientações para este alerta", Notice, steps);
    }

    private static List<GuidanceStep> BaseSteps() =>
    [
        new("Confirme se a compra é mesmo desconhecida",
            "Veja no app ou na fatura do banco. Muitas cobranças aparecem com o nome da empresa processadora, " +
            "e podem ser assinaturas, compras de familiares ou parcelas antigas."),
        new("Bloqueie o cartão se não reconhecer",
            "Use o app do banco ou o telefone oficial (no verso do cartão ou no site do banco) para bloquear " +
            "temporariamente ou cancelar o cartão."),
        new("Conteste a cobrança com o emissor",
            "Abra a contestação pelo canal oficial do banco, anote o protocolo e guarde prints e comprovantes."),
        new("Troque senhas e reforce a proteção",
            "Troque a senha do app do banco e do e-mail, ative a verificação em duas etapas e revise os aparelhos conectados."),
        new("Desconfie de contatos que pedem dados",
            "Seu banco não deve pedir senha completa, CVV ou código de verificação por telefone, mensagem ou link. " +
            "Na dúvida, desligue e ligue você mesmo para o número oficial."),
        new("Se a movimentação foi um Pix",
            "Acione o banco imediatamente e pergunte sobre o Mecanismo Especial de Devolução (MED) do Pix. " +
            "O tempo importa, então não espere."),
        new("Guarde as evidências",
            "Mantenha prints, protocolos e mensagens. Se o banco orientar, registre também um boletim de ocorrência.")
    ];
}
