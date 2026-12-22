# Deploy do ORLESS

Nada aqui substitui validar o fluxo no seu ambiente. Prints e coleção Postman são a evidência da entrega.

## 1. Banco (PostgreSQL gerenciado)
Qualquer PostgreSQL acessível pela API. A connection string aceita o formato Npgsql (`Host=...;Database=...;Username=...;Password=...`) ou URL `postgresql://...`.
No Supabase com o *Session pooler*, o usuário é `postgres.<id-do-projeto>`.

## 2. Migrations
As migrations ficam em `src/Orless.Api/Migrations`. Para gerar uma nova a partir do modelo atual **sem rodar nada na sua máquina**:
Actions → **Gerar migration (manual)** → *Run workflow* (dê um nome que descreva a mudança) → baixe o artefato `migrations` → copie o conteúdo para
`src/Orless.Api/Migrations` e faça commit. Com `Database__MigrateOnStartup=true`, a API aplica ao iniciar.

> O repositório tem uma única migration, `InitialCreate`, que cria todas as tabelas em um banco vazio. Se o banco já tiver tabelas de uma versão antiga, ela falha: use um banco novo.

## 3. Segurança do banco (Supabase)
Tabelas novas não vêm com RLS. Depois de aplicar a migration, habilite RLS em todas as tabelas do schema `public` (a API conecta com o dono do banco e não é afetada):
`users, financial_connections, consent_events, financial_accounts, account_profiles, trusted_merchants, fraud_alerts, fraud_alert_reasons, audit_logs, __EFMigrationsHistory`.

## 4. API (Render, via Dockerfile)
Variáveis: ver `.env.example`. Mínimo: `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Database__MigrateOnStartup=true`, `Cors__Origins__0=<URL do frontend>`.
Atrás do proxy do Render, o IP do cliente vem de `X-Forwarded-For` (já tratado). Verifique `/health` e `/swagger`.
Em produção real: `Swagger__Enabled=false`.

## 5. Frontend (Vercel)
Root Directory `web`; build `npm run build`; saída `dist/orless-web/browser`. Edite `web/public/config.js` com a URL da API. O `vercel.json` inclui rewrite de SPA e cabeçalhos de segurança (CSP em *report-only*).

## 6. Validação
Rode a coleção Postman contra a URL online (23 requisições com testes) e guarde os prints.
