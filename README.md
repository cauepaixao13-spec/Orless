# ORLESS

Plataforma independente de **monitoramento inteligente de movimentações financeiras**: identifica transações potencialmente
suspeitas, analisa o comportamento individual do usuário e apresenta **alertas explicáveis**, sem se tornar um repositório de extratos.

> **O ORLESS aponta indícios; nunca afirma que algo é fraude.** "Anomalia" e "suspeita" são classificações do motor;
> "fraude confirmada" só existe como status informado pelo próprio usuário (por exemplo, depois de o banco confirmar).
> Projeto acadêmico em evolução, **não pronto para produção** (ver `docs/SEGURANCA.md`).

## Estado real do projeto

| Item | Situação |
|---|---|
| Motor de risco explicável (10 regras), perfil agregado, importação CSV/OFX | Implementado e testado (77 testes automatizados) |
| Privacidade por design (sem tabela de transações, arquivos descartados, retenção, exportar/excluir) | Implementado |
| Camada de provedores de Open Finance (interface, conexões, consentimento, expiração, revogação, falhas) | Implementada |
| **Integração com Open Finance real** | **Não existe.** Depende de parceria habilitada (`docs/OPEN_FINANCE.md`) |
| Provedor de demonstração | **Dados simulados**, identificados como tal em toda a interface |
| MFA, testes de intrusão, notificações, aplicativo móvel | Planejados, não implementados |

## Arquitetura

```
Angular (Vercel)  ──HTTPS/JWT──▶  ASP.NET Core 10 (Render)  ──EF Core──▶  PostgreSQL (Supabase)
                                      │
            ┌─────────────────────────┼───────────────────────────┐
            ▼                         ▼                           ▼
   Importação CSV/OFX         Conexões e consentimentos      Motor de risco
   (em memória, descartada)   IFinancialProvider ──▶ provedor simulado   (regras + perfil agregado)
                                      │
                      Serviço de retenção (alertas e logs vencidos, consentimentos expirados)
```

- **Monólito modular** (Auth, Importing, Providers, Risk, Services, Controllers, Contracts, Domain, Data).
- Contas e conexões não podem ser duplicadas: mesma instituição, tipo e 4 últimos dígitos (ou apelido, sem os dígitos) responde 409.
- O motor recebe o perfil por parâmetro, então pode ser complementado por um modelo estatístico/ML no futuro sem mudar o resto.

## Privacidade (resumo; detalhes em `docs/PRIVACIDADE.md`)

- Não pede nem guarda senha bancária, CVV ou número completo de cartão.
- **Não existe tabela de transações.** Persistem: perfil agregado (histogramas, contagens, hashes), alertas com metadados mínimos e dados de cadastro.
- Arquivos CSV/OFX são processados em memória e **descartados** (`fileStored: false`).
- Retenção: alertas 90 dias (180 se contestados), logs 180 dias, configurável.
- O usuário exporta seus dados, apaga alertas/perfis, revoga consentimentos e exclui a conta.

## Motor de risco

Cada regra soma pontos (máximo 100); alerta a partir de **40**; **suspeita** a partir de **70**, caso contrário **anomalia**.

| Regra | Pontos | Ideia |
|---|---|---|
| Valor fora do padrão | 45–55 | Acima de Q3 + 3×IQR do perfil (mínimo R$ 500) |
| Horário incomum | 20 | Saída ≥ R$ 100 de madrugada, rara no perfil |
| Sequência de compras | 40 | 4+ saídas com ≤ 10 min entre si |
| Teste de cartão | 35 | Em sequência, 3+ compras de até R$ 5 |
| Cobrança repetida | 30 | Mesmo valor e estabelecimento em ≤ 30 min |
| Possível internacional | 15 | Descrição sugere compra no exterior |
| Estabelecimento novo | 30 | Compra ≥ R$ 300 e acima do típico, sem histórico |
| Destino de transferência novo | 35 | Pix/TED ≥ R$ 500 para destino desconhecido |
| Cobrança recorrente diferente | 45 | Assinatura com valor ≥ 30% diferente do habitual |
| Estabelecimento reconhecido | −40 | O usuário já reconheceu antes (aprendizado) |

Cada alerta mostra a pontuação, a classificação, os fatores com seus pontos, uma explicação em linguagem simples e orientações.

## Executando localmente

Pré-requisitos: .NET SDK 10, Node 22 e um PostgreSQL acessível (instalado localmente ou na nuvem).

```
cd src/Orless.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=orless;Username=postgres;Password=SUA_SENHA"
dotnet user-secrets set "Jwt:Key" "<chave-aleatoria-com-32-ou-mais-caracteres>"
dotnet ef database update      # aplica as migrations
dotnet run                     # http://localhost:5000/swagger

cd ../../web
npm install
npm start                      # http://localhost:4200  (aponte web/public/config.js para a API)
```

## Variáveis de configuração

Veja `.env.example`. Principais: `ConnectionStrings__DefaultConnection`, `Jwt__Key` (mín. 32 caracteres), `Cors__Origins__N`,
`Database__MigrateOnStartup`, `Providers__Demo__Enabled`, `Retention__*`, `Swagger__Enabled`.

## Endpoints

🔒 = exige `Authorization: Bearer <token>`.

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/auth/register`, `/api/auth/login` | Cadastro e login (limite de tentativas e bloqueio temporário) |
| GET 🔒 | `/api/auth/me` | Usuário autenticado |
| POST 🔒 | `/api/auth/change-password` | Troca de senha |
| GET 🔒 | `/api/dashboard` | Visão geral (alertas, conexões, atividade agregada) |
| GET/POST 🔒 | `/api/accounts` | Contas para importação manual (com resumo do perfil) |
| DELETE 🔒 | `/api/accounts/{id}` | Remove conta, perfil e alertas |
| POST 🔒 | `/api/accounts/{id}/import?learn=true` | Analisa CSV/OFX (descartado após o uso) |
| GET 🔒 | `/api/connections/institutions` | Provedores e instituições (simuladas marcadas) |
| GET/POST 🔒 | `/api/connections` | Lista e cria conexões (consentimento) |
| POST 🔒 | `/api/connections/{id}/sync` | Sincronização incremental |
| DELETE 🔒 | `/api/connections/{id}?deleteData=true` | Revoga o consentimento |
| GET 🔒 | `/api/connections/{id}/events` | Histórico do consentimento |
| GET 🔒 | `/api/alerts` | Alertas (filtros: status, classification, accountId, level) |
| GET 🔒 | `/api/alerts/{id}`, `/api/alerts/{id}/guidance` | Detalhe com fatores e orientações |
| PATCH 🔒 | `/api/alerts/{id}/status` | Open, Recognized, Disputed, ConfirmedFraud |
| GET | `/api/privacy/policy` | Política de dados (pública) |
| GET 🔒 | `/api/privacy/export` | Exporta os dados do titular |
| DELETE 🔒 | `/api/privacy/data` | Apaga alertas, perfis e estabelecimentos reconhecidos |
| DELETE 🔒 | `/api/privacy/account` | Exclui a conta (confirma a senha) |
| GET | `/api/guidance`, `/health` | Orientações gerais e saúde |

## Testes

```
dotnet test        # parser CSV/OFX, perfil agregado (inclui teste de privacidade), motor de risco, provedor simulado, extrato demo
```
Coleção Postman em `postman/` e extrato fictício em `samples/extrato_demo.csv` (o motor deve encontrar exatamente 7 alertas).
A CI (`.github/workflows/ci.yml`) compila e testa a API e compila o frontend.

## Documentação

`docs/OPEN_FINANCE.md` · `docs/PRIVACIDADE.md` · `docs/SEGURANCA.md` · `docs/DEPLOY.md` · `DOCUMENTACAO_FUNCIONAL.md` · `docs/ROTEIRO_APRESENTACAO.md`

## Autor

Cue, SENAI Bahia.
