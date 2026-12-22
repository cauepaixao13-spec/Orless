# Documentação técnica: ORLESS

Como o sistema é construído e por quê. Regras de negócio e funcionalidades: [`DOCUMENTACAO_FUNCIONAL.md`](../DOCUMENTACAO_FUNCIONAL.md).
Uso das telas: [`MANUAL_DO_USUARIO.md`](MANUAL_DO_USUARIO.md).

## 1. Tecnologias

| Camada | Tecnologia |
|---|---|
| Frontend | Angular 22 (componentes standalone, signals, rotas com lazy loading), TypeScript 6 |
| API | ASP.NET Core 10 (C#), Entity Framework Core 10, Swagger |
| Banco | PostgreSQL (driver Npgsql) |
| Autenticação | JWT (HMAC-SHA256) e BCrypt |
| Testes | xUnit e coleção Postman |
| Publicação | Docker/Render (API), Vercel (frontend), Supabase (banco), GitHub Actions (CI) |

## 2. Arquitetura

```mermaid
flowchart LR
  U[Navegador<br/>Angular] -->|HTTPS + JWT| C[Controllers]
  subgraph API[API ASP.NET Core]
    C --> I[Importing<br/>CSV / OFX]
    C --> S[Services<br/>conexões, análise, auditoria]
    S --> P[Providers<br/>simulado]
    S --> R[Risk<br/>motor + perfil]
    I --> S
    J[RetentionService<br/>a cada 6 h] --> S
  end
  S --> D[(PostgreSQL)]
```

É um **monólito modular**: uma única aplicação, dividida em pastas com responsabilidades separadas.

| Pasta em `src/Orless.Api` | Responsabilidade |
|---|---|
| `Controllers` | Recebem a requisição, validam e respondem |
| `Contracts` | Formatos de entrada e saída da API (DTOs) |
| `Auth` | Geração do token e leitura do usuário autenticado |
| `Services` | Regras de aplicação: conexões, análise, auditoria, retenção, identidade de contas, travas |
| `Importing` | Leitura de CSV e OFX, em memória |
| `Providers` | Contrato de provedor de Open Finance e o provedor simulado |
| `Risk` | Motor de risco e perfil de comportamento (sem acesso a banco) |
| `Domain` / `Data` / `Migrations` | Entidades, mapeamento e versões do banco |

No frontend (`web/src/app`): `core` (API, sessão, guarda de rota, modelos), `pages` (uma por tela) e `shared` (componentes reutilizáveis).

## 3. Modelo de dados

```mermaid
erDiagram
  users ||--o{ financial_connections : possui
  users ||--o{ financial_accounts : possui
  financial_connections ||--o{ consent_events : registra
  financial_connections |o--o{ financial_accounts : origina
  financial_accounts ||--o| account_profiles : tem
  financial_accounts ||--o{ fraud_alerts : gera
  financial_accounts ||--o{ trusted_merchants : reconhece
  fraud_alerts ||--|{ fraud_alert_reasons : explica
```

| Tabela | Conteúdo | Restrições importantes |
|---|---|---|
| `users` | Nome, e-mail, hash da senha | E-mail único |
| `financial_connections` | Instituição, estado, validade do consentimento, última sincronização | |
| `consent_events` | Histórico do consentimento | |
| `financial_accounts` | Apelido, instituição, 4 últimos dígitos, tipo | `ConnectionId` vazio quando é cadastro manual |
| `account_profiles` | Perfil agregado em JSON e marca d'água | Um por conta |
| `fraud_alerts` | Movimentação sinalizada, pontuação, situação | Conta + impressão digital únicos |
| `fraud_alert_reasons` | Fatores e pontos do alerta | |
| `trusted_merchants` | Hash de estabelecimentos reconhecidos | Conta + hash únicos |
| `audit_logs` | Trilha de segurança | Sem chave estrangeira: sobrevive à exclusão do usuário, desvinculada dele |

**Não existe tabela de transações.** Exclusões são em cascata: apagar um usuário, uma conexão ou uma conta apaga tudo o que depende deles.

## 4. Fluxos principais

### Importação de extrato

```mermaid
sequenceDiagram
  actor U as Usuário
  participant A as API
  participant M as Motor de risco
  participant B as Banco
  U->>A: envia CSV ou OFX
  A->>A: lê em memória, rejeita linhas inválidas ou futuras
  A->>B: trava a conta e carrega o perfil
  A->>M: movimentações + perfil + reconhecidos
  M-->>A: alertas com fatores e pontos
  A->>B: grava alertas novos e atualiza o perfil
  A-->>U: resumo (arquivo descartado)
```

### Ciclo de vida da conexão

```mermaid
stateDiagram-v2
  [*] --> Active: consentimento concedido
  [*] --> ProviderUnavailable: falha ao conectar
  Active --> Expired: prazo venceu
  Active --> Revoked: usuário desconectou
  Active --> ProviderUnavailable: provedor fora do ar
  ProviderUnavailable --> Active: nova tentativa com sucesso
  Expired --> [*]: apagar
  Revoked --> [*]: apagar
```

Reconectar uma instituição expirada ou revogada cria uma nova conexão e **reaproveita as contas mantidas**, com seus alertas.

## 5. Motor de risco

Regras determinísticas em `Risk/RiskEngine.cs`, aplicadas só a saídas. Os pontos se somam (de 0 a 100): **40 ou mais gera alerta**; **70 ou mais é suspeita**; abaixo disso, anomalia.

| Código | Quando dispara | Pontos |
|---|---|---|
| `VALOR_ATIPICO` | Valor acima do limite Q3 + 3 × (Q3 − Q1), com mínimo de R$ 500; 55 se passar do dobro do limite | 45 ou 55 |
| `HORARIO_INCOMUM` | Saída de R$ 100 ou mais entre 0h e 4h59, quando menos de 10% das saídas são nesse horário | 20 |
| `RAJADA` | 4 ou mais saídas com até 10 min entre uma e outra | 40 |
| `TESTE_DE_CARTAO` | Rajada com 3 ou mais compras de até R$ 5 | 35 |
| `COBRANCA_REPETIDA` | Mesmo valor (R$ 20 ou mais) e estabelecimento em até 30 min | 30 |
| `POSSIVEL_INTERNACIONAL` | Descrição sugere compra no exterior, R$ 100 ou mais, rara no histórico | 15 |
| `NOVO_ESTABELECIMENTO` | Primeira compra no local, R$ 300 ou mais e acima do valor típico | 30 |
| `TRANSFERENCIA_NOVO_DESTINO` | Pix, TED ou DOC de R$ 500 ou mais para destino inédito | 35 |
| `REAJUSTE_RECORRENTE` | Cobrança que se repetia com o mesmo valor muda 30% ou mais | 45 |
| `ESTABELECIMENTO_RECONHECIDO` | O usuário já reconheceu esse estabelecimento | −40 |

**Exemplo** (extrato de demonstração): saque internacional de R$ 2.000 às 3h12 = valor atípico 55 + estabelecimento novo 30 + horário 20 + internacional 15 = 120, limitado a **100: suspeita**.

- **Histórico mínimo:** regras de valor, horário, novidade e internacional exigem 10 saídas.
- **Extrato sem horário:** se o arquivo só tem a data (ou o mesmo horário fixo em todas as linhas), as regras de horário, rajada e cobrança repetida são ignoradas, porque dariam falsos alertas.

### Perfil agregado

Guarda contagens, faixas de valor e de horário, totais por dia (até 60 dias) e hashes de estabelecimentos; nunca a lista de compras.
A **marca d'água** é a data da última movimentação incorporada: reimportar o mesmo extrato não conta nada duas vezes.
A **impressão digital** de cada alerta (hash de data, estabelecimento e valor) impede alertas repetidos.

## 6. Duplicidade e concorrência

- **Mesma conta:** instituição e tipo iguais e, se os dois cadastros têm os 4 últimos dígitos, dígitos iguais; se faltam em algum, apelido igual. Acentos, maiúsculas, espaços e pontuação são ignorados (`Services/AccountIdentity.cs`). Resposta: 409.
- **Mesma instituição:** só uma conexão com consentimento válido por vez. Resposta: 409.
- **Requisições simultâneas** (clique duplo, duas abas): a API trava a linha do usuário ou da conta no banco (`SELECT ... FOR UPDATE`, em `Services/RowLocks.cs`), e a segunda requisição espera a primeira terminar.

## 7. API

Lista de rotas no [`README.md`](../README.md#endpoints); contrato completo e testável em `/swagger`. Erros seguem o formato `ProblemDetails`, com a mensagem em `title`:

```json
{ "title": "Esta conta já está cadastrada como \"Cartão principal\" (Banco Exemplo).", "status": 409 }
```

| Código | Significado |
|---|---|
| 200 / 201 / 204 | Sucesso |
| 400 | Dados inválidos |
| 401 | Sem token, token vencido ou credenciais inválidas |
| 404 | Não existe ou pertence a outro usuário |
| 409 | Conflito: duplicidade, limite de contas, conexão ainda ativa ou operação simultânea |
| 422 | Arquivo sem nenhuma linha válida |
| 429 | Excesso de tentativas |

## 8. Segurança e privacidade

Resumo: senha só como hash, token de 60 minutos, bloqueio após 5 falhas de login, limite de requisições por IP, isolamento por usuário em toda consulta e nenhum extrato armazenado.
Detalhes e pendências: [`SEGURANCA.md`](SEGURANCA.md) e [`PRIVACIDADE.md`](PRIVACIDADE.md).

## 9. Testes

| Tipo | Cobertura | Última execução (22/12/2026) |
|---|---|---|
| Automatizados (`dotnet test`) | Leitura de CSV/OFX, perfil, motor, provedor simulado, duplicidade de contas, extrato demo | 77 aprovados |
| API (coleção Postman) | 23 requisições do fluxo completo, em ambiente local com PostgreSQL 16 | 37 verificações aprovadas |

**Lacuna conhecida:** controllers e serviços que usam o banco (inclusive a concorrência) são verificados pelo Postman e manualmente, sem testes de integração na CI.

## 10. Decisões de projeto

| Decisão | Motivo | Custo aceito |
|---|---|---|
| Não guardar transações | Reduz o impacto de um vazamento e respeita a minimização de dados | Não há histórico para consultar nem reprocessar |
| Regras em vez de IA | Cada alerta pode ser explicado; não há dados rotulados para treinar | Limites fixos, com falsos positivos e negativos |
| Monólito modular | Simples de publicar e manter neste tamanho | Escala como um bloco só |
| Provedor por interface | Um provedor real entra sem mudar motor nem telas | O retorno do redirecionamento bancário ainda não existe |
| Trava no banco contra duplicidade | Funciona com mais de uma instância da API e não exige migration | Requisições do mesmo usuário esperam na fila |
