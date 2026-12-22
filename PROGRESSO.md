# PROGRESSO: ORLESS

## Estado atual (nova etapa: reestruturação)

| Frente | Situação | Como foi verificado |
|---|---|---|
| Motor de risco v2 (10 regras, classificação anomalia/suspeita, explicação) | Pronto | 77 testes automatizados executados no .NET 10 |
| Perfil agregado sem histórico bruto (inclui teste de privacidade) | Pronto | Testes executados |
| Importação CSV e OFX em memória, arquivo descartado | Pronto | Testes executados (parsers) |
| Camada de provedores + provedor simulado identificado | Pronto | Testes executados (provedor e normalização) |
| Persistência, serviços e controllers (conexões, consentimento, retenção, privacidade) | Pronto | Coleção Postman (23 requisições, 37 verificações) executada localmente contra PostgreSQL 16 |
| Frontend redesenhado (10 páginas/estados) | Pronto | `ng build` passou; fluxos principais executados em navegador (Chromium) |
| Revisão de segurança | Feita | `docs/SEGURANCA.md` (o que foi corrigido e o que está pendente) |

## Dependências externas (não dá para resolver só com código)
- **Open Finance real:** parceria/provedor habilitado, contrato, credenciais, homologação (`docs/OPEN_FINANCE.md`).
- Validação jurídica (LGPD, regras do Open Finance, retenção, transferência internacional).
- Teste de intrusão, MFA, backup, monitoramento.

## Antes de cada entrega
1. Push na `main`: a CI compila e testa; a Vercel publica o frontend e o Render publica a API.
2. Conferir no painel do Render se o deploy do último commit terminou.
3. Conferir se o RLS está habilitado nas tabelas do Supabase (`docs/DEPLOY.md`).
4. Rodar a coleção Postman contra a URL pública e guardar os prints.
