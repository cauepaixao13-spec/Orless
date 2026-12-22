# Open Finance no ORLESS: situação real, arquitetura e dependências

> **Situação atual:** não há integração real com nenhuma instituição. O único provedor implementado é o **provedor simulado
> de demonstração**, que gera dados fictícios e é identificado como tal na API e na interface. Nada aqui foi testado contra
> uma instituição ou um provedor real.

## 1. O que a pesquisa mostrou (nível de evidência entre colchetes)

- O Open Finance Brasil é regulado pelo Banco Central e pelo CMN, a partir da Resolução Conjunta nº 1/2020 **[C: texto no portal de normativos do BCB]**.
  O compartilhamento é feito **por consentimento do cliente**, e o escopo inclui dados de contas e de cartão de crédito **[S: material do Sicredi e do BCB]**.
- A **Resolução Conjunta nº 21, de 22/10/2026**, reformulou as regras de **parcerias**: instituições participantes podem
  compartilhar dados com *entidades parceiras* por meio de uma instituição integradora; há exigência de autorização do cliente
  por parceiro, controles contra repasse a terceiros e contra engenharia reversa de dados transacionais, e o BCB pode vetar
  parcerias **[S: Machado Meyer, Legal 500, Let's Money, Capital Aberto, Finsiders]**. **VALIDAR** o texto oficial e com assessoria jurídica.
- Há provedores de integração (por exemplo, a Pluggy) com planos B2B; o preço público encontrado parte de **R$ 2.500 por mês**,
  com período de teste **[S: páginas de terceiros; conferir no site oficial]**. A Belvo e outros não foram pesquisados.

**Não confirmado nesta pesquisa:** os contratos de API oficiais (endpoints, versões, escopos exatos), a latência de atualização
dos dados e os requisitos de homologação. Por isso **nenhum endpoint, credencial ou capacidade foi inventado no código**.

## 2. O que existe no código

| Peça | Arquivo | Função |
|---|---|---|
| Contrato único de provedor | `Providers/IFinancialProvider.cs` | Instituições, consentimento (criar, consultar, revogar), contas, transações |
| Resultado tipado de falhas | `Providers/ProviderModels.cs` | `Unavailable`, `ConsentExpired`, `ConsentRevoked`, `RateLimited`, `Unauthorized`, `Unknown` |
| Registro de provedores | `FinancialProviderRegistry` | Resolve o provedor pelo código; vários podem coexistir |
| Normalização | `Providers/ProviderNormalizer.cs` | Converte a transação de qualquer provedor no formato interno, em memória |
| Gestão de conexões e consentimentos | `Services/ConnectionService.cs` | Criar, sincronizar (incremental), expirar, revogar, tratar falhas |
| Provedor **simulado** | `Providers/DemoFinancialProvider.cs` | Dados fictícios determinísticos, falha simulada e consentimento curto |

### Ciclo de vida da conexão

`Pending → Active → (Expired | Revoked | ProviderUnavailable | Error)`

- **Expiração:** `ConsentExpiresAt` vem do provedor. Conexões vencidas são marcadas como `Expired` na listagem, na sincronização e pelo serviço de retenção.
- **Revogação:** o provedor é avisado (`RevokeConsentAsync`), a conexão passa a `Revoked`, nenhuma sincronização é aceita, os perfis derivados são apagados e, opcionalmente, também as contas e os alertas.
- **Exclusão:** uma conexão encerrada pode ser apagada pelo usuário (`DELETE /api/connections/{id}/permanent`).
- **Reconexão:** só há uma conexão válida por instituição; ao reconectar, as contas mantidas passam para a nova conexão.
- **Falhas:** cada categoria de falha vira um estado e uma mensagem sem dado sensível; a sincronização não perde dados já analisados.
- **Sincronização incremental:** busca a partir da marca d'água do perfil (menos 1 dia); transações mais antigas que a marca d'água não são contadas duas vezes, e alertas são deduplicados por impressão digital.
- **Prevenção de duplicidade:** o ORLESS não guarda transações, então a deduplicação usa a marca d'água (perfil) e a impressão digital (alertas).

### Como a demonstração fica identificada

- `IsDemo = true` na conexão, na conta e no alerta; chips "Dados simulados" e banners no frontend.
- Nomes de instituição com "(DEMONSTRAÇÃO)". Instituições de teste: uma que **falha** (provedor indisponível) e outra com **consentimento de 2 minutos**, para exercitar expiração.
- Desativável com `Providers__Demo__Enabled=false`.

## 3. O que depende de terceiros para ter dados bancários reais

1. **Escolher o caminho regulatório** (**VALIDAR** com jurídico): atuar como *entidade parceira* de uma instituição integradora habilitada, ou buscar autorização como participante. A primeira é a realista para uma startup.
2. **Contratar um provedor/integradora** e obter credenciais de sandbox e produção, termos comerciais e custos por conexão.
3. **Cumprir a Resolução Conjunta nº 21/2026** (autorização do cliente por parceiro, proibição de repasse e de engenharia reversa, comunicação de parcerias).
4. **Homologação** do fluxo de consentimento e dos escopos no ambiente do provedor.
5. **Contrato de operador de dados (LGPD)** com o provedor e análise de transferência internacional, se ele processar dados fora do Brasil.
6. **Implementar `IFinancialProvider`** para o provedor escolhido (sem alterar motor, conexões ou frontend). O fluxo real costuma exigir redirecionamento para
   a instituição e um *callback*; o contrato já prevê `ConsentGrant.AuthorizationUrl`, mas o endpoint de retorno **ainda não existe**.
7. **Frequência de atualização:** depende da instituição e do provedor; não há garantia de tempo real. Confirmar antes de prometer qualquer coisa ao usuário.

## 4. Regras de ouro do projeto para o provedor real

- Nunca receber nem guardar senha, CVV ou credenciais bancárias; guardar apenas o identificador do consentimento.
- Tokens do provedor ficam no servidor, nunca no navegador.
- Os dados chegam em memória, passam pelo motor e são descartados; persistem só alertas e o perfil agregado.
- Nada de revenda ou repasse de dados a terceiros.
