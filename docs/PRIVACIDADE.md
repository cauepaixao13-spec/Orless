# Privacidade por design: o que o ORLESS guarda, por quê e por quanto tempo

Princípio central: **o ORLESS não é um repositório de extratos.** Transações são processadas em memória e descartadas. O que
permanece são dados derivados e mínimos, que **continuam sendo dados pessoais** quando ligados a uma pessoa (não os tratamos como anônimos).

## Inventário

| Dado | Onde | Finalidade | Retenção |
|---|---|---|---|
| Nome, e-mail, hash BCrypt da senha | `users` | Conta e autenticação | Até a exclusão da conta |
| Apelido, instituição e 4 últimos dígitos | `financial_accounts` | Identificar a conta monitorada | Até a exclusão |
| Conexão: instituição, estado, permissões, validade, última sincronização | `financial_connections`, `consent_events` | Gestão e prova do consentimento | Até a exclusão |
| **Perfil agregado**: contagens, histograma de valores, histograma de horários, hashes de estabelecimentos, agregados por dia | `account_profiles` | Saber o que é "habitual" para esta conta | Até apagar dados/conexão; apagado ao revogar |
| Alerta: data, descrição resumida, valor, pontuação, motivos | `fraud_alerts`, `fraud_alert_reasons` | Mostrar e explicar a movimentação sinalizada | 90 dias (180 se contestado ou confirmado) |
| Estabelecimentos reconhecidos (somente hash) | `trusted_merchants` | Reduzir falsos positivos | Até apagar dados |
| Trilha de segurança (eventos, hash do e-mail para bloqueio de login) | `audit_logs` | Segurança e prevenção de abuso | 180 dias |

Os prazos são configuráveis (`Retention__*`) e são uma **proposta**: **VALIDAR** com assessoria jurídica (inclusive a retenção de logs de acesso exigida em lei).

## O que não é armazenado

Senhas, CVV ou códigos de autenticação do banco; número completo de cartão; **arquivos CSV/OFX** (lidos em memória e descartados); **extrato ou histórico detalhado de transações** (não existe tabela de transações).

## Como o perfil detecta padrões sem guardar o histórico

- **Valores:** histograma em faixas logarítmicas; os quartis são estimados dele. Não há lista de valores.
- **Horários:** contagem por hora do dia.
- **Estabelecimentos:** hash SHA-256 com sal **por conta** (o mesmo estabelecimento tem hashes diferentes em contas diferentes); o nome não é guardado.
- **Cobranças recorrentes:** guarda-se um *token* em hash do valor; o valor em reais só é gravado **depois que o mesmo valor se repete** (assinatura).
- **Marca d'água:** data da última transação incorporada, para não contar o mesmo período duas vezes.
- Um teste automatizado garante que o perfil serializado **não contém** nomes de estabelecimento, descrições nem valores de compras isoladas.

## Importação de arquivos

`POST /api/accounts/{id}/import` lê os bytes, interpreta CSV ou OFX, executa o motor, grava alertas e (opcionalmente) o perfil e **devolve `fileStored: false`**.
A opção `learn=false` faz uma análise pontual sem alterar o perfil.

## Direitos e controles do titular (na interface, em Configurações)

- **Exportar** os dados que o ORLESS guarda (`GET /api/privacy/export`), em JSON.
- **Apagar alertas e perfis** (`DELETE /api/privacy/data`).
- **Excluir a conta** (`DELETE /api/privacy/account`, com senha): revoga conexões, apaga tudo, e desvincula os registros de segurança do usuário.
- **Consentimentos:** lista, histórico e revogação em Conexões.
- **Política legível** em `GET /api/privacy/policy` (pública).

## Revogação do consentimento

1. O usuário desconecta a instituição (ou revoga no banco).
2. O ORLESS chama `RevokeConsentAsync` no provedor, marca a conexão como `Revoked` e registra o evento.
3. Nenhuma sincronização nova é aceita para essa conexão.
4. Os perfis agregados são apagados; com "apagar dados", contas e alertas também.
5. Alertas mantidos seguem a retenção e são apagados automaticamente.
6. A qualquer momento, o usuário pode **apagar** a conexão encerrada, com contas, alertas e histórico do consentimento.

## Logs

O log de aplicação não registra dados financeiros (o log de comandos do EF Core fica em `Warning`). A trilha de segurança guarda eventos
e identificadores pseudonimizados (hash do e-mail), nunca e-mail em claro, senha ou valores.

## Pontos para validação jurídica (não resolvidos aqui)

Base legal por finalidade; necessidade de RIPD; encarregado; prazos de retenção; **transferência internacional** (a hospedagem atual usa regiões nos EUA: Render/Oregon e Supabase/us-west-2);
contratos com operadores; e o enquadramento do ORLESS frente às regras do Open Finance.
