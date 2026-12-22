# ORLESS — Frontend (Angular)

Aplicação Angular (standalone components, signals, rotas com lazy loading) que consome a API do ORLESS.

## Executar
```bash
npm install
# edite public/config.js e aponte para a API (ex.: http://localhost:5000 ou a URL em produção)
npm start          # http://localhost:4200
```
A API libera por padrão a origem `http://localhost:4200` (CORS). Em produção, configure `Cors__Origins__0` na API com a URL do frontend.

## Build
```bash
npm run build      # saída em dist/orless-web/browser
```
O endereço da API fica em `public/config.js` (copiado para a raiz do site); pode ser trocado no deploy **sem recompilar**.

## Telas
Login/cadastro · Visão geral · Conexões · Central de alertas · Detalhe do alerta · Importar extrato (contas e arquivo) · Orientações · Configurações (privacidade, consentimentos e segurança). Veja o [manual do usuário](../docs/MANUAL_DO_USUARIO.md).

## Deploy como site estático
Qualquer hospedagem estática serve (publique `dist/orless-web/browser`). Como é uma SPA, configure o fallback para `index.html`; o arquivo `public/_redirects` já cobre hospedagens que o aceitam.
