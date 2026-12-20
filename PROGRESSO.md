# PROGRESSO: ORLESS

## Estado atual (nova etapa: reestruturação)

| Frente | Situação | Como foi verificado |
|---|---|---|
| Motor de risco v2 (10 regras, classificação anomalia/suspeita, explicação) | Pronto | 60 testes executados no .NET 10 |
| Perfil agregado sem histórico bruto (inclui teste de privacidade) | Pronto | Testes executados |
| Importação CSV e OFX em memória, arquivo descartado | Pronto | Testes executados (parsers) |
| Camada de provedores + provedor simulado identificado | Pronto | Testes executados (provedor e normalização) |
| Persistência, serviços e controllers (conexões, consentimento, retenção, privacidade) | Escrito | Compila (0 erros) contra ASP.NET Core 10 real e pacotes NuGet simulados; **não executado contra PostgreSQL** |
| Frontend redesenhado (10 páginas/estados) | Escrito | `ng build` passou; contratos e endpoints conferidos por script; **não visto em navegador** |
| Revisão de segurança | Feita | `docs/SEGURANCA.md` (o que foi corrigido e o que está pendente) |

## Dependências externas (não dá para resolver só com código)
- **Open Finance real:** parceria/provedor habilitado, contrato, credenciais, homologação (`docs/OPEN_FINANCE.md`).
- Validação jurídica (LGPD, regras do Open Finance, retenção, transferência internacional).
- Teste de intrusão, MFA, backup, monitoramento.

## Passos para colocar no ar (sua parte)
1. Subir estes arquivos no GitHub (substituindo os existentes).
2. Actions → *Gerar migration (manual)* → baixar o artefato → colocar em `src/Orless.Api/Migrations` e fazer commit.
3. Render faz o deploy; a API aplica a migration. Depois, habilitar RLS nas tabelas novas (ver `docs/DEPLOY.md`).
4. Vercel faz o deploy do frontend.
5. Rodar a coleção Postman e conferir 7 alertas no extrato demo.
6. Olhar o frontend no navegador e anotar o que ajustar.
