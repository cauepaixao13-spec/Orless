# Roteiro de apresentação — OR- (22/12/2026)

Duração-alvo: **8 a 10 minutos** (6 de fala + 3 de demonstração) e perguntas.
Regra de ouro: **diga o que o projeto é e o que não é.** A banca costuma valorizar honestidade técnica.

## Antes de entrar (checklist)
- [ ] API e frontend **abertos 10 minutos antes** (planos gratuitos "dormem"; a primeira chamada pode demorar).
- [ ] Usuário de demonstração já criado e **uma conta vazia** pronta (para mostrar a importação ao vivo).
- [ ] `samples/extrato_demo.csv` na área de trabalho, fácil de achar.
- [ ] **Plano B:** versão rodando em `localhost` + prints e um vídeo curto da demonstração, caso a internet falhe.
- [ ] Coleção Postman aberta em outra aba (para mostrar que a API online responde).
- [ ] Conferir **antes** que a análise do extrato demo gera os 5 alertas esperados. Se o número for outro, ajuste a fala; não force o slide.

## Fala por slide

**1. Capa (30 s).** "O OR- é uma ferramenta para o consumidor ver, no próprio extrato, movimentações que fogem do padrão e saber o que fazer. É um projeto acadêmico: aponta indícios, não confirma fraude."

**2. O problema (1 min).** Metade dos brasileiros sofreu alguma fraude em 2024, segundo a Serasa Experian, e o uso indevido de cartão de crédito foi o tipo mais frequente (47,9%). O paradoxo: o cartão é visto como o meio mais seguro. *Cite a fonte em voz alta.*

**3. A proposta (1 min).** O que faz: importa CSV, aplica regras explicáveis, mostra os motivos, orienta contestação. O que **não** promete: tempo real, Open Finance real, confirmação de fraude. "O banco já detecta muita coisa em tempo real; o espaço do OR- é a visão do próprio consumidor, com explicação e orientação."

**4. Como detecta (1 min 30 s).** Seis regras determinísticas, cada uma com pontos. Alerta a partir de 40, alto a partir de 70. Por que regras e não IA: com poucos dados, regras são explicáveis e auditáveis; ML fica como evolução, quando houver dados.

**5. Demonstração (3 min).** Roteiro abaixo.

**6. Arquitetura (45 s).** Angular, ASP.NET Core 10, PostgreSQL com EF Core. Monólito modular de propósito: microsserviços não se justificam neste estágio. Segurança: JWT, BCrypt, limite de tentativas, só 4 últimos dígitos.

**7. Limites e próximos passos (45 s).** Seja direto: sem Open Finance real, detecção posterior ao fato, regras podem errar, e **ninguém provou que o consumidor pagaria**. Próximo passo: testar com 5 a 10 usuários.

## Demonstração (passo a passo)
1. Abrir o frontend online → **Criar conta** (ou entrar).
2. **Contas** → cadastrar "Cartão demo" (últimos 4 dígitos fictícios).
3. Abrir a conta → **Importar** `extrato_demo.csv`. Mostrar o relatório (importadas / duplicadas / rejeitadas).
4. **Importar o mesmo arquivo de novo** → 0 novas (deduplicação). Vale 10 segundos.
5. **Executar análise** → mostrar o resumo.
6. **Resumo (dashboard)** → indicador, gráfico com os dias de alerta em destaque.
7. **Alertas** → abrir o de maior risco; ler **os motivos e os pontos** em voz alta.
8. Marcar como **"Não reconheço / contestei"** e mostrar as **orientações** (bloquear, contestar, golpe do falso atendente).
9. (Se sobrar tempo) Postman: rodar a coleção e mostrar os testes verdes.

## Perguntas prováveis da banca
- **Por que alguém usaria isso em vez do app do banco?** Visão consolidada de várias contas e orientação pós-alerta; o banco só vê o próprio banco. Reconheça que a validação de mercado ainda está pendente.
- **Funciona em tempo real?** Não. Analisa o extrato depois do fato. Em tempo real exigiria Open Finance com participante autorizado ou integrador.
- **E os falsos positivos?** Mínimo de 10 saídas de histórico para regras estatísticas, limiar de 40 pontos, motivos explicados e o usuário pode marcar "reconheço". Mesmo assim, podem ocorrer.
- **Por que não usar machine learning?** Poucos dados rotulados e necessidade de explicar cada alerta. É evolução futura.
- **E a LGPD?** Minimização (4 últimos dígitos, sem CVV/senha), isolamento por usuário, exclusão de conta e dados. Não faço afirmação jurídica definitiva: precisaria de parecer.
- **Os dados da demonstração são reais?** Não. O extrato é fictício.
- **Como foi o deploy?** Docker, banco PostgreSQL, variáveis de ambiente fora do repositório, migrations versionadas.
- **O que faria com mais tempo?** Open Finance por integrador, notificações, ajuste das regras com dados reais, testes com usuários.

## O que NÃO dizer
- Que o sistema "detecta fraude" ou "impede golpes". Ele **sinaliza indícios**.
- Que o mercado está validado ou que há demanda comprovada.
- Números que não estão nas fontes citadas.
