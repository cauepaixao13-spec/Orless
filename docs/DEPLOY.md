# Deploy do OR- (Sprint 04)

Passos do desafio: 4 (banco externo), 5 (variáveis), 6 (deploy), 7 (validação online).
Nada aqui foi executado pelo autor deste guia; registre suas próprias evidências (prints, URL, saídas).

## 1. Banco SQL Server (Passo 4)
Duas opções:
- **Local, para a demonstração:** SQL Server Express (gratuito, instalado direto no Windows, sem Docker). Connection string: `Server=localhost\\SQLEXPRESS;Database=orless;Trusted_Connection=True;TrustServerCertificate=True`.
- **Nuvem, para o Passo 4 de verdade:** um SQL Server gerenciado. Confira no site do provedor o plano gratuito vigente e seus limites (o Azure SQL Database tem oferta gratuita, sujeita a condições). Nesse caso, a connection string usa `User Id` e `Password` de um usuário próprio, e o banco deve liberar o IP da plataforma de deploy.

Como a API precisa de um banco acessível pela internet para ser avaliada online, a opção de nuvem é a que atende o Passo 4. Use `Database__TrustServerCertificate=true` apenas se o provedor exigir.

## 2. Variáveis de ambiente (Passo 5)
Cadastre no painel da plataforma de deploy (nunca no GitHub):
```
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=<string do passo 1>
Jwt__Key=<chave aleatória com 32+ caracteres>
Jwt__Issuer=Orless
Jwt__Audience=Orless.Client
Cors__Origins__0=<URL do frontend, quando existir>
Database__MigrateOnStartup=true
```
Gere a chave com, por exemplo: `openssl rand -base64 48`.

## 3. Migrations (antes do primeiro deploy)
As migrations ficam versionadas no repositório (pasta `Migrations`). Gere e commite localmente:
```bash
cd src/Orless.Api
dotnet ef migrations add InitialCreate   # ou AddAccountsAndTransactions / AddFraudAlerts, conforme o estado
```
Revise o código gerado antes de commitar. Com `Database__MigrateOnStartup=true` a API aplica as migrations ao subir. Para produção real, prefira aplicar em um passo de deploy separado, com backup.

## 4. Deploy da API (Passo 6)
O repositório tem `Dockerfile` na raiz. Em plataformas que constroem a partir do GitHub (por exemplo Render ou Railway; confira o plano gratuito vigente):
1. Conecte o repositório.
2. Escolha deploy por Docker (raiz do repositório).
3. Cadastre as variáveis do passo 2.
4. Publique e aguarde o build.
A plataforma informa a porta pela variável `PORT`, que a API já lê.

Atenção: planos gratuitos costumam "dormir" por inatividade, e a primeira requisição pode demorar. Acesse a URL alguns minutos antes da apresentação.

## 5. Validação online (Passo 7)
1. `GET <URL>/health` deve responder 200.
2. Abra `<URL>/swagger`.
3. Fluxo: registrar → Authorize com o token → criar conta → importar `samples/extrato_demo.csv` → analisar → listar alertas → dashboard.
4. Resultado esperado com o extrato de demonstração: **5 alertas** (eletrônicos de madrugada, rajada de testes de cartão, duas cobranças internacionais repetidas, saque internacional).
5. Reimportar o mesmo CSV deve resultar em 0 novas transações.
6. Exporte uma coleção do Postman com essas chamadas para a pasta `postman/`.

## Problemas comuns
- Erro de connection string: nome da variável diferente (`ConnectionStrings__DefaultConnection`, com dois underscores).
- Porta: a API precisa escutar em `PORT`.
- Firewall/SSL do banco bloqueando a conexão.
- Migrations não aplicadas.
- `Jwt__Key` ausente ou com menos de 32 caracteres: a API não sobe.

## Frontend (opcional para a Sprint 04, necessário para a apresentação)
1. `cd web && npm ci && npm run build` (saída em `dist/orless-web/browser`).
2. Publique essa pasta em uma hospedagem estática (confira o plano gratuito vigente do provedor escolhido) com fallback de SPA para `index.html`.
3. Edite `config.js` no site publicado: `window.__ORLESS_API__ = 'https://<URL_DA_API>';`
4. Na API, defina `Cors__Origins__0=https://<URL_DO_FRONTEND>` e reinicie.
