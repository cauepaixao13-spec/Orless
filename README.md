<div align="center">

<img src="web/public/favicon.svg" alt="Logo do ORLESS" width="88">

# ORLESS

**Monitoramento inteligente de movimentações financeiras**

Identifica o que foge do seu padrão, explica o motivo e não guarda o seu extrato.

[![CI](https://github.com/cauepaixao13-spec/Orless/actions/workflows/ci.yml/badge.svg)](https://github.com/cauepaixao13-spec/Orless/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Angular 22](https://img.shields.io/badge/Angular-22-DD0031?logo=angular&logoColor=white)
![TypeScript 6](https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)

[**Acessar o site**](https://orless-web.vercel.app) · [**API (Swagger)**](https://orless-api.onrender.com/swagger) · [**Manual do usuário**](docs/MANUAL_DO_USUARIO.md) · [**Documentação técnica**](docs/DOCUMENTACAO_TECNICA.md)

<img src="docs/img/painel.png" alt="Tela de visão geral do ORLESS, com contas, saídas, gráfico de atividade e alertas em aberto" width="820">

</div>

> [!IMPORTANT]
> O ORLESS aponta **indícios** e nunca afirma que algo é fraude: quem confirma é o banco.
> É um projeto acadêmico, com conexões bancárias **simuladas**, e não está pronto para produção.

## Sumário

- [Funcionalidades](#funcionalidades)
- [Telas](#telas)
- [Arquitetura](#arquitetura)
- [Motor de risco](#motor-de-risco)
- [Privacidade](#privacidade)
- [Como executar](#como-executar)
- [API](#api)
- [Testes](#testes)
- [Situação do projeto](#situação-do-projeto)
- [Documentação](#documentação)
- [Autor](#autor)

## Funcionalidades

- **Importação de extrato** em CSV ou OFX, analisado em memória e descartado.
- **Alertas explicáveis**, com pontuação, motivos e orientação do que fazer.
- **Perfil de comportamento** por conta, que aprende o padrão sem guardar as transações.
- **Conexões com consentimento**: autorizar, sincronizar, desconectar e apagar (bancos simulados).
- **Proteção contra duplicidade** de contas, conexões e alertas.
- **Controle dos dados** pelo usuário: exportar, apagar e excluir a conta.

## Telas

| Importar extrato | Conexões |
|:---:|:---:|
| <img src="docs/img/importar.png" alt="Tela de importação de extrato com o resultado da análise" width="400"> | <img src="docs/img/conexoes.png" alt="Tela de conexões financeiras" width="400"> |

Mais telas no [manual do usuário](docs/MANUAL_DO_USUARIO.md).

## Arquitetura

```mermaid
flowchart LR
    W["Angular<br/>Vercel"] -->|HTTPS + JWT| A["API ASP.NET Core<br/>Render"]
    A --> I["Importação<br/>CSV / OFX"]
    A --> C["Conexões e<br/>consentimentos"]
    I --> M["Motor de risco"]
    C --> M
    A --> D[("PostgreSQL<br/>Supabase")]
```

A API é um **monólito modular**: uma única aplicação, dividida em módulos com responsabilidades separadas.

<details>
<summary><b>Estrutura de pastas</b></summary>

```text
Orless/
├── src/Orless.Api/      API em ASP.NET Core
├── web/                 Site em Angular
├── tests/Orless.Tests/  Testes automatizados
├── postman/             Coleção de requisições da API
├── samples/             Extratos fictícios para demonstração
└── docs/                Documentação e imagens
```

</details>

## Motor de risco

Cada regra soma pontos, até o máximo de 100. A partir de **40** pontos é gerado um alerta de **anomalia**; a partir de **70**, de **suspeita**.

<details>
<summary><b>Ver as 10 regras</b></summary>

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

</details>

**Exemplo:** saque internacional de R$ 2.000 às 3h12 = valor atípico (55) + estabelecimento novo (30) + horário incomum (20) + internacional (15) = 120, limitado a **100: suspeita**.

## Privacidade

- **Não existe tabela de transações.** Ficam só o cadastro, o perfil agregado, os alertas e os registros de consentimento e de segurança.
- Nunca pede senha do banco, CVV ou número completo do cartão.
- Alertas são apagados após 90 dias (180 se contestados ou confirmados).

Detalhes em [Privacidade](docs/PRIVACIDADE.md) e [Segurança](docs/SEGURANCA.md).

## Como executar

**Pré-requisitos:** [.NET SDK 10](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org) e um PostgreSQL acessível.

**1. Clone o projeto**

```bash
git clone https://github.com/cauepaixao13-spec/Orless.git
cd Orless
```

**2. Configure e inicie a API**

```bash
cd src/Orless.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=orless;Username=postgres;Password=SUA_SENHA"
dotnet user-secrets set "Jwt:Key" "<chave-aleatoria-com-32-ou-mais-caracteres>"
dotnet tool install --global dotnet-ef
dotnet ef database update
dotnet run
```

A API abre em `http://localhost:5000/swagger`.

**3. Aponte o site para a API local**

Em `web/public/config.js`, troque o endereço por `http://localhost:5000`. Sem isso, o site usa a API publicada. Não envie essa troca para o repositório.

**4. Inicie o site, em outro terminal**

```bash
cd web
npm install
npm start
```

O site abre em `http://localhost:4200`.

As demais variáveis estão em [`.env.example`](.env.example), e a publicação na nuvem, no [guia de deploy](docs/DEPLOY.md).

> [!TIP]
> Para testar, importe `samples/extrato_demo.csv`: em uma conta nova, o sistema deve gerar exatamente 7 alertas.

## API

O contrato completo está no [Swagger](https://orless-api.onrender.com/swagger).

<details>
<summary><b>Ver as rotas</b></summary>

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
| DELETE 🔒 | `/api/connections/{id}/permanent` | Apaga uma conexão já encerrada, com contas, alertas e histórico |
| GET 🔒 | `/api/connections/{id}/events` | Histórico do consentimento |
| GET 🔒 | `/api/alerts` | Alertas (filtros: status, classification, accountId, level) |
| GET 🔒 | `/api/alerts/{id}`, `/api/alerts/{id}/guidance` | Detalhe com fatores e orientações |
| PATCH 🔒 | `/api/alerts/{id}/status` | Open, Recognized, Disputed, ConfirmedFraud |
| GET | `/api/privacy/policy` | Política de dados (pública) |
| GET 🔒 | `/api/privacy/export` | Exporta os dados do titular |
| DELETE 🔒 | `/api/privacy/data` | Apaga alertas, perfis e estabelecimentos reconhecidos |
| DELETE 🔒 | `/api/privacy/account` | Exclui a conta (confirma a senha) |
| GET | `/api/guidance`, `/health` | Orientações gerais e saúde |

</details>

## Testes

```bash
dotnet test
```

| Tipo | Cobertura | Última execução (22/12/2026) |
|---|---|---|
| Automatizados | Leitura de CSV/OFX, perfil, motor de risco, duplicidade e provedor simulado | 77 aprovados |
| Coleção Postman | 23 requisições do fluxo completo da API, em ambiente local | 37 verificações aprovadas |

A cada envio, o GitHub Actions compila e testa a API e compila o site.

## Situação do projeto

| Item | Situação |
|---|---|
| Motor de risco, perfil agregado e importação de extrato | ✅ Implementado |
| Exportação, exclusão e retenção de dados | ✅ Implementado |
| Conexões, consentimento e sincronização | 🧪 Com dados simulados |
| Open Finance com bancos reais | ⏳ Depende de [parceria habilitada](docs/OPEN_FINANCE.md) |
| Login em duas etapas, notificações e testes de intrusão | ⏳ Planejado |

## Documentação

| Documento | Conteúdo |
|---|---|
| [`DOCUMENTACAO_FUNCIONAL.md`](DOCUMENTACAO_FUNCIONAL.md) | Objetivo, regras de negócio e funcionalidades |
| [`docs/DOCUMENTACAO_TECNICA.md`](docs/DOCUMENTACAO_TECNICA.md) | Arquitetura, banco de dados, fluxos, motor de risco e decisões |
| [`docs/MANUAL_DO_USUARIO.md`](docs/MANUAL_DO_USUARIO.md) | Como usar cada tela, com imagens |
| [`docs/DEPLOY.md`](docs/DEPLOY.md) | Publicação na nuvem |
| [`docs/SEGURANCA.md`](docs/SEGURANCA.md) · [`docs/PRIVACIDADE.md`](docs/PRIVACIDADE.md) | Revisão de segurança e tratamento de dados |
| [`docs/OPEN_FINANCE.md`](docs/OPEN_FINANCE.md) | Situação do Open Finance e o que falta para usar dados reais |
| [`docs/ROTEIRO_APRESENTACAO.md`](docs/ROTEIRO_APRESENTACAO.md) | Roteiro da apresentação |

## Autor

**Cauê Oliveira da Paixão** · [@cauepaixao13-spec](https://github.com/cauepaixao13-spec)

Projeto Final do curso Back End, SENAI Bahia, Salvador, 2026. Docente: João Marcelo Dias.
