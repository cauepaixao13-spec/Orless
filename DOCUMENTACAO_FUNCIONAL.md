# Documentação Funcional — OR- (Orless)

## 1. Objetivo do sistema
Ajudar o consumidor a **identificar possíveis fraudes em movimentações de cartão** de forma independente do aplicativo do banco: o usuário importa o extrato, o sistema aponta movimentações fora do padrão, **explica o motivo de cada alerta** e orienta como proceder.

O OR- trabalha com **indícios**. Nenhum alerta confirma fraude; a confirmação e a contestação são feitas com o banco ou o emissor do cartão.

## 2. Perfis de usuário
| Perfil | O que pode fazer |
|---|---|
| Visitante | Cadastrar-se, entrar e ler as orientações gerais de segurança |
| Usuário autenticado | Gerenciar suas contas, importar extratos, analisar, revisar alertas e ver o dashboard (apenas os próprios dados) |

## 3. Regras de negócio
| ID | Regra |
|---|---|
| RN01 | O e-mail é único no cadastro e é normalizado para minúsculas |
| RN02 | A senha tem de 8 a 72 caracteres e é armazenada somente como hash BCrypt |
| RN03 | Cada usuário acessa apenas seus próprios dados; recurso de outro usuário responde 404 |
| RN04 | Cada usuário pode ter até 10 contas/cartões |
| RN05 | Do cartão guarda-se somente os 4 últimos dígitos (minimização de dados). CVV, senhas e número completo não são armazenados |
| RN06 | Convenção de valores: **negativo = saída**; positivo = entrada. Apenas saídas são analisadas |
| RN07 | Reimportar o mesmo arquivo não duplica transações (chave de deduplicação por data, descrição, valor e ocorrência) |
| RN08 | Linhas inválidas do CSV são rejeitadas e relatadas com o número da linha; as válidas são importadas |
| RN09 | Um alerta é criado quando a pontuação de risco é **≥ 40**; **≥ 70** é risco alto, de 40 a 69 é médio |
| RN10 | Regras que dependem do histórico exigem **pelo menos 10 saídas**, para evitar falsos positivos com pouco dado |
| RN11 | Alertas marcados pelo usuário como reconhecidos ou contestados **não são alterados nem removidos** por novas análises |
| RN12 | A pontuação é um indício a ser verificado; todo alerta e orientação trazem essa ressalva |

### Regras do motor de risco (pontos)
| Regra | Condição | Pontos |
|---|---|---|
| Valor atípico | Saída acima de Q3 + 3×IQR do histórico da conta (mínimo de R$ 500) | 45 (55 se mais que o dobro do limite) |
| Horário incomum | Saída ≥ R$ 100 entre 0h e 5h, quando menos de 10% do histórico ocorre nesse horário | 20 |
| Rajada | 4 ou mais saídas com intervalos de até 10 min entre si (um único alerta) | 40 |
| Teste de cartão | Dentro de uma rajada, 3 ou mais compras de até R$ 5 | 35 |
| Cobrança repetida | Mesma descrição e valor (≥ R$ 20) em até 30 min, fora de rajadas | 30 |
| Possível internacional | Descrição com INTL, INTERNACIONAL, USD, EUR ou GBP e valor ≥ R$ 100, raro no histórico | 15 |

A pontuação soma as regras (máximo 100). Cada alerta traz a lista de motivos com os pontos e a explicação em texto.

## 4. Funcionalidades principais
| ID | Funcionalidade | Descrição |
|---|---|---|
| RF01 | Cadastro e login | Cria usuário e autentica com JWT |
| RF02 | Contas e cartões | Cadastro com nome, instituição e 4 últimos dígitos |
| RF03 | Importação de extrato | Upload de CSV com relatório de importadas, duplicadas e rejeitadas |
| RF04 | Histórico de transações | Listagem paginada com filtro por período |
| RF05 | Análise de risco | Motor de regras determinísticas que gera alertas explicáveis |
| RF06 | Central de alertas | Listagem por risco, filtros por nível e status, detalhe com motivos |
| RF07 | Acompanhamento | Marcar alerta como reconhecido ou contestado |
| RF08 | Assistente de segurança | Orientações gerais e específicas por alerta (bloqueio, contestação, senhas, golpes de falso atendente, Pix) |
| RF09 | Dashboard | Totais, alertas por nível e status, gastos dos últimos 30 dias, principais alertas e indicador de segurança (Calm, Review, Attention) |

## 5. Fluxo principal de uso
1. Cadastrar-se e entrar.
2. Criar uma conta/cartão.
3. Importar o extrato CSV.
4. Executar a análise.
5. Ver o dashboard e a central de alertas.
6. Abrir um alerta, ler os motivos e as orientações.
7. Marcar o alerta como reconhecido ou contestado.

## 6. Respostas e erros esperados
| Situação | Código HTTP |
|---|---|
| Sucesso | 200 |
| Recurso criado | 201 |
| Exclusão sem conteúdo | 204 |
| Dados inválidos | 400 |
| CSV sem nenhuma linha válida | 422 |
| Sem token ou credenciais inválidas | 401 |
| Recurso inexistente ou de outro usuário | 404 |
| Conflito (e-mail já cadastrado, limite de contas, importação concorrente) | 409 |
| Excesso de tentativas nas rotas de autenticação | 429 |

## 7. Persistência
PostgreSQL acessado via Entity Framework Core. Tabelas: `users`, `financial_accounts`, `transactions`, `fraud_alerts`, `fraud_alert_reasons`. O esquema é versionado por migrations.

## 8. Limitações
- **Sem integração real com bancos.** Nesta versão a entrada de dados é CSV. O Open Finance exigiria participação regulada ou integrador contratado, o que está fora do escopo acadêmico.
- **Detecção posterior ao fato.** O sistema analisa o extrato depois que a movimentação ocorreu; não bloqueia nem previne em tempo real.
- **Regras heurísticas.** Podem gerar falsos positivos e falsos negativos. Não há aprendizado de máquina nesta versão.
- **Horários em UTC** por simplificação; o CSV não informa fuso.
- **CSV em UTF-8:** arquivos em outras codificações podem exibir acentos incorretos.
- **Identificação de transação internacional** por palavras na descrição, que é uma aproximação.
- **Validação de mercado pendente:** não há evidência de disposição a pagar pelo serviço; isso precisa ser testado com usuários reais.
- Demonstração acadêmica; não é um produto financeiro pronto para operar.
