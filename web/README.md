# OR- — Frontend (Angular)

Aplicação Angular (standalone components, signals, rotas com lazy loading) que consome a API do OR-.

## Executar
```bash
npm install
# edite public/config.js e aponte para a API (ex.: https://localhost:7xxx ou a URL em produção)
npm start          # http://localhost:4200
```
A API libera por padrão a origem `http://localhost:4200` (CORS). Em produção, configure `Cors__Origins__0` na API com a URL do frontend.

## Build
```bash
npm run build      # saída em dist/orless-web/browser
```
O endereço da API fica em `public/config.js` (copiado para a raiz do site); pode ser trocado no deploy **sem recompilar**.

## Telas
Login/cadastro · Resumo (dashboard) · Contas · Detalhe da conta (importar CSV, analisar, transações) · Central de alertas · Detalhe do alerta (motivos, status, orientações) · Orientações gerais.

## Deploy como site estático
Qualquer hospedagem estática serve (publique `dist/orless-web/browser`). Como é uma SPA, configure o fallback para `index.html`; o arquivo `public/_redirects` já cobre hospedagens que o aceitam.
