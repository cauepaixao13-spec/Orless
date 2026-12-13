# PROGRESSO — OR- (Orless)

Apresentação: 22/12/2026

| Etapa | Descrição | Status |
|---|---|---|
| 1 | Fundação da API: EF Core + SQL Server, JWT, Swagger, health, Docker | Compila (contra stubs, 0 erros); falta build com pacotes reais |
| 2 | Migrations e execução local | Migration InitialCreate gerada no seu PC (SQL Server); falta `database update` |
| 3 | Deploy online (banco SQL Server na nuvem + API) | Guia em docs/DEPLOY.md; falta executar |
| 4 | Contas, transações e importação de CSV | Parser testado de verdade (passou); EF/controllers compilam contra stubs |
| 5 | Motor de regras de risco, alertas explicáveis, orientações e dashboard (API) | Motor testado de verdade (passou); controllers compilam contra stubs |
| 6 | Frontend Angular (login, importação, dashboard, alertas, orientações) | Escrito e COMPILADO (ng build OK); falta testar contra a API real |
| 7 | CI (GitHub Actions), testes de integração e revisão de segurança | CI escrita (não executada); integração e revisão pendentes |
| 8 | README e documentação funcional | Rascunho completo; falta URLs reais |
| 9 | Ensaio e revisão da entrega (docs/RASTREABILIDADE_SPRINT04.md) | Roteiro (docs/ROTEIRO_APRESENTACAO.md), deck de 7 slides e coleção Postman prontos; ensaio pendente |

## O que foi verificado de fato (e o que não foi)
- **Executado e aprovado (.NET 10 SDK real):** os 23 testes de `tests/Orless.Tests` (parser de CSV, motor de risco e extrato de demonstração, que gera exatamente 5 alertas), rodados com um mini-xUnit local, sem alterar o código dos testes.
- **Compilado, 0 erros e 0 avisos:** a API inteira (Program, controllers, serviços, DbContext), mas contra *stubs* escritos por mim para EF Core, JWT, Swagger e BCrypt. Isso valida o meu código; **não** valida o uso real dessas bibliotecas.
- **Compilado:** `ng build` do frontend.
- **NÃO verificado:** restore dos pacotes NuGet reais (versões `10.0.*`, Swashbuckle 9.0.6), queries EF contra SQL Server, migrations, Swagger, deploy, frontend rodando contra a API, CI, Dockerfile.

## Decisão de stack
- Banco trocado de PostgreSQL para **SQL Server** por decisão do autor (sem Docker, SQL Server Express local). O brief original pedia PostgreSQL: registrar essa mudança na documentação entregue.
