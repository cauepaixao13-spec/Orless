# Documentação funcional: ORLESS

## 1. Objetivo
Monitorar movimentações financeiras do usuário de forma independente do aplicativo do banco, identificar as que fogem do seu padrão e
**explicar o motivo**, orientando o que fazer, sem armazenar extratos. O sistema **não** afirma que uma transação é fraude.

## 2. Perfis
| Perfil | Pode |
|---|---|
| Visitante | Cadastrar-se, entrar, ler a política de privacidade e as orientações gerais |
| Usuário autenticado | Conectar instituições (hoje, só o provedor simulado), importar extratos, revisar alertas, gerir consentimentos e dados (apenas os próprios) |

## 3. Regras de negócio
| ID | Regra |
|---|---|
| RN01 | E-mail único, normalizado em minúsculas; senha de 8 a 72 caracteres, armazenada só como hash BCrypt |
| RN02 | Após 5 falhas de login em 15 minutos para o mesmo e-mail, o login é bloqueado temporariamente |
| RN03 | Cada usuário acessa apenas os próprios dados; recurso alheio responde 404 |
| RN04 | Cadastro manual permitido até o usuário ter 10 contas no total; do cartão guardam-se só os 4 últimos dígitos |
| RN05 | **Transações não são armazenadas.** Persistem apenas alertas (metadados mínimos) e o perfil agregado |
| RN06 | Arquivos CSV/OFX são processados em memória e descartados; limite de 5 MB e 5.000 linhas |
| RN07 | Valor negativo = saída; só saídas são analisadas. Lançamentos com data futura são rejeitados |
| RN08 | O perfil incorpora apenas transações posteriores à sua marca d'água, evitando contar o mesmo período duas vezes |
| RN09 | Alerta quando a pontuação é ≥ 40; **suspeita** se ≥ 70, senão **anomalia** |
| RN10 | Regras estatísticas e de novidade exigem pelo menos 10 saídas de histórico |
| RN11 | O motor nunca classifica fraude confirmada; esse status só é definido pelo usuário |
| RN12 | Reconhecer um alerta registra o estabelecimento (hash) como reconhecido e reduz o risco de ocorrências futuras, de forma explicada (−40) |
| RN13 | Alertas não são duplicados ao reimportar ou ressincronizar (impressão digital) |
| RN14 | Retenção: alertas 90 dias (180 se contestados/confirmados); logs 180 dias; consentimentos vencidos são marcados como expirados |
| RN15 | Revogar uma conexão avisa o provedor, bloqueia novas sincronizações e apaga os perfis derivados; opcionalmente apaga contas e alertas |
| RN16 | Dados do provedor de demonstração são sempre identificados como simulados |
| RN17 | O usuário pode exportar seus dados, apagar alertas/perfis e excluir a conta (com confirmação de senha) |
| RN18 | A mesma conta não pode ser cadastrada duas vezes: instituição e tipo iguais e os mesmos 4 últimos dígitos (ou o mesmo apelido, se faltarem os dígitos). Acentos, maiúsculas e espaços são ignorados |
| RN19 | Só pode haver uma conexão com consentimento válido por instituição; ao reconectar, as contas mantidas são reaproveitadas |
| RN20 | Uma conexão só pode ser apagada depois de encerrada (desconectada, expirada ou que falhou ao conectar); apagar remove contas, alertas e histórico |
| RN21 | Em extratos sem horário, as regras de madrugada, sequência e cobrança repetida não são aplicadas |

Regras do motor, com limites e pontos: `docs/DOCUMENTACAO_TECNICA.md`, seção 5.

## 4. Funcionalidades
| ID | Funcionalidade |
|---|---|
| RF01 | Cadastro e login (limite de tentativas), troca de senha |
| RF02 | Conexões financeiras: consentimento explícito, estado, validade, permissões, última sincronização, histórico, desconexão e exclusão |
| RF03 | Sincronização incremental e tratamento de falhas do provedor (indisponível, expirado, limite de consultas) |
| RF04 | Cadastro e remoção de contas; importação de extrato CSV/OFX com relatório (lidas, alertas novos, rejeitadas) e opção de calibrar o perfil |
| RF05 | Motor de risco explicável com perfil comportamental agregado |
| RF06 | Central de alertas com filtros por status e classificação |
| RF07 | Análise do alerta: pontuação, fatores com pontos, explicação, orientações |
| RF08 | Acompanhamento: reconheço, contestei, fraude confirmada (informada pelo usuário), reabrir |
| RF09 | Painel: indicadores, atividade monitorada, conexões e alertas recentes |
| RF10 | Privacidade: política, exportação, exclusão de dados e de conta; consentimentos |
| RF11 | Estados de tela: carregando, vazio, erro, sem conexão e provedor indisponível |

## 5. Fluxo principal
1. Criar conta e entrar.
2. Conectar uma instituição (simulada) ou importar um extrato.
3. A análise gera alertas e o perfil agregado.
4. Abrir um alerta e ler os fatores.
5. Reconhecer ou contestar.
6. Gerir consentimentos e dados em Configurações.

## 6. Respostas esperadas
200/201/204 sucesso · 400 dados inválidos · 401 sem token ou credenciais inválidas · 404 inexistente ou de outro usuário ·
409 conflito (e-mail, conta ou conexão duplicada, limite de contas, conexão ainda ativa, operação concorrente) · 422 arquivo sem linhas válidas · 429 excesso de tentativas.

## 7. Limitações
- **Sem Open Finance real**; o provedor existente é simulado. A frequência de atualização dos dados reais dependerá do provedor.
- Detecção posterior ao fato, por regras heurísticas, com falsos positivos e negativos possíveis; sem aprendizado de máquina.
- O perfil precisa de histórico; com pouco dado, as regras estatísticas ficam desligadas.
- Transações mais antigas que a marca d'água não alteram o perfil; fingerprints de transações idênticas no mesmo instante podem variar entre lotes.
- Horários em UTC por simplificação.
- Sem MFA e sem recuperação de senha; sessões não são revogadas ao trocar a senha.
- Demonstração acadêmica: não é um produto financeiro pronto para operar.
