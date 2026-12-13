# OR- (Orless)

Plataforma de segurança financeira pessoal que ajuda o consumidor a **identificar possíveis fraudes em movimentações de cartão**, explica o motivo de cada alerta e orienta o que fazer. Projeto acadêmico (SENAI Bahia) desenvolvido como MVP.

> **Importante:** o OR- aponta *indícios*. Uma pontuação de risco **não confirma fraude**; a confirmação e a contestação são feitas com o banco ou emissor do cartão. Esta é uma demonstração acadêmica, não um produto financeiro pronto para operar comercialmente.

## Acesso online
- API: `<URL_DA_API>`
- Swagger: `<URL_DA_API>/swagger`
- Health check: `<URL_DA_API>/health`
- Repositório: `<URL_DO_REPOSITORIO>`

## Tecnologias
- C# e **ASP.NET Core 10** (Web API, controllers)
- **Entity Framework Core 10** com migrations
- **SQL Server** (Microsoft.EntityFrameworkCore.SqlServer)
- **Angular 22** + TypeScript (frontend em `web/`)
- Autenticação **JWT**, senhas com **BCrypt**
- Swagger (Swashbuckle) para documentação e testes da API
- xUnit para testes automatizados
- Docker (deploy) e Git/GitHub

## Como funciona (resumo)
1. O usuário se cadastra e cria uma conta/cartão (somente nome, instituição e 4 últimos dígitos).
2. Importa um extrato **CSV** (nesta versão, sem integração real com bancos).
3. O **motor de regras determinísticas** analisa as saídas e gera alertas explicáveis.
4. O usuário vê o resumo no dashboard, marca alertas como *reconhecido* ou *contestado* e recebe orientações de segurança.

## Pré-requisitos
- .NET SDK 10
- SQL Server Express (gratuito, instalado direto no Windows) ou um SQL Server acessível
- Ferramenta do EF Core: `dotnet tool install --global dotnet-ef`

## Executando localmente
```bash
git clone <URL_DO_REPOSITORIO> && cd Orless

cd src/Orless.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\\SQLEXPRESS;Database=orless;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:Key" "<chave-aleatoria-com-32-ou-mais-caracteres>"

dotnet ef database update                 # aplica as migrations
dotnet run
```
A API sobe em `http://localhost:5000` e abre o Swagger (`/swagger`). Use esse endereço em `web/public/config.js`.

> Não defina `Database__MigrateOnStartup=true` localmente ao gerar migrations: o `dotnet ef` executa o início da aplicação.

## Configuração (variáveis de ambiente)
Veja `.env.example`. Em produção, defina no painel da plataforma de deploy (nunca no repositório):

| Variável | Descrição |
|---|---|
| `ConnectionStrings__DefaultConnection` | Connection string do SQL Server (ex.: `Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True`) |
| `Jwt__Key` | Chave secreta do JWT (mínimo 32 caracteres) |
| `Jwt__Issuer` / `Jwt__Audience` | Emissor e público do token (padrão `Orless` / `Orless.Client`) |
| `Cors__Origins__0` | Origem permitida do frontend |
| `Database__TrustServerCertificate` | `true` só se o banco usar certificado não confiável (ex.: SQL Server Express local) |
| `Database__MigrateOnStartup` | `true` aplica migrations ao iniciar |
| `PORT` | Porta de escuta (definida pela plataforma de deploy) |

## Frontend
```bash
cd web
npm install
# edite public/config.js com a URL da API
npm start        # http://localhost:4200
```
Detalhes em `web/README.md`.

## Testes
```bash
dotnet test
```
Cobrem o parser de CSV, o motor de risco e a leitura do extrato de demonstração (`samples/extrato_demo.csv`).

## Endpoints da API
Rotas marcadas com 🔒 exigem `Authorization: Bearer <token>`.

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/auth/register` | Cadastra usuário e devolve token |
| POST | `/api/auth/login` | Autentica e devolve token JWT |
| GET 🔒 | `/api/auth/me` | Dados do usuário autenticado |
| GET 🔒 | `/api/accounts` | Lista contas/cartões do usuário |
| POST 🔒 | `/api/accounts` | Cadastra conta/cartão |
| GET 🔒 | `/api/accounts/{id}` | Detalha uma conta |
| DELETE 🔒 | `/api/accounts/{id}` | Remove conta e suas transações |
| GET 🔒 | `/api/accounts/{id}/transactions` | Lista transações (paginação; filtros `from`, `to`) |
| POST 🔒 | `/api/accounts/{id}/transactions/import` | Importa extrato CSV (`multipart/form-data`, campo `file`) |
| POST 🔒 | `/api/accounts/{id}/analyze` | Executa o motor de risco e atualiza os alertas |
| GET 🔒 | `/api/alerts` | Lista alertas (filtros `accountId`, `level`, `status`; paginação) |
| GET 🔒 | `/api/alerts/{id}` | Detalha um alerta com seus motivos |
| PATCH 🔒 | `/api/alerts/{id}/status` | Marca como `Open`, `Recognized` ou `Disputed` |
| GET 🔒 | `/api/alerts/{id}/guidance` | Orientações sob medida para o alerta |
| GET | `/api/guidance` | Orientações gerais (compra não reconhecida) |
| GET 🔒 | `/api/dashboard` | Resumo de movimentações, alertas e indicador de segurança |
| GET | `/health` | Verificação de saúde |

### Formato do CSV
```
data;descricao;valor
05/12/2026 14:30;MERCADO CENTRAL;-136,08
```
Separador `;` ou `,`; data `dd/MM/yyyy` ou `yyyy-MM-dd` (hora opcional); valor negativo = saída. Limites: 5 MB, 5.000 linhas, UTF-8.

## Estrutura do repositório
```
src/Orless.Api/
  Auth/            JWT, DTOs de autenticação
  Controllers/     Endpoints da API
  Contracts/       DTOs de entrada e saída
  Data/            DbContext (EF Core) e mapeamentos
  Domain/          Entidades e enums
  Importing/       Parser de CSV
  Risk/            Motor de regras de risco
  Services/        Importação, sincronização de alertas, orientações
  Infrastructure/  Utilitários (connection string)
tests/Orless.Tests/  Testes automatizados
web/                 Frontend Angular
.github/workflows/   CI (build e testes da API; build do frontend)
samples/             Extrato fictício de demonstração
docs/                Deploy e rastreabilidade da entrega
```

## Segurança e privacidade
- Não armazena CVV, senhas bancárias, credenciais de internet banking nem número completo de cartão.
- Dados isolados por usuário (recursos de outros usuários respondem 404).
- Senhas com BCrypt; rate limit nas rotas de autenticação; segredos fora do repositório.

## Limitações conhecidas
Veja `DOCUMENTACAO_FUNCIONAL.md`, seção "Limitações".

## Autor
<Seu nome> — SENAI Bahia
