# Manual do usuário: ORLESS

O ORLESS analisa suas movimentações, avisa quando algo foge do seu padrão e explica o motivo. Ele aponta **indícios**: quem confirma uma fraude é o seu banco.

> Nesta versão, os bancos da tela Conexões são **simulados**. Para analisar um extrato seu, use **Importar extrato**.

## 1. Criar conta e entrar

Acesse https://orless-web.vercel.app, abra **Criar conta** e informe nome, e-mail e uma senha de 8 caracteres ou mais. Não use a senha do seu banco.
Depois de 5 senhas erradas em 15 minutos, o acesso fica bloqueado por um tempo. A sessão dura 60 minutos.

## 2. Visão geral

Mostra contas monitoradas, saídas dos últimos 30 dias, alertas em aberto e os mais importantes. No gráfico, as barras vermelhas são dias com alerta.

![Visão geral](img/painel.png)

## 3. Importar extrato

1. Escolha a conta ou clique em **+ Cadastrar nova conta/cartão**. Informe apenas os 4 últimos dígitos, nunca o número completo.
2. Escolha o arquivo CSV ou OFX baixado do seu banco (até 5 MB).
3. Deixe marcada a opção de calibrar o perfil para o ORLESS aprender o seu padrão.
4. Clique em **Analisar arquivo**. O arquivo é descartado depois da análise.

![Importar extrato](img/importar.png)

O CSV precisa das colunas `data`, `descricao` e `valor`, com saídas negativas:

```
data;descricao;valor
05/12/2026 14:30;MERCADO CENTRAL;-120,50
```

O horário é opcional, mas sem ele o ORLESS não consegue detectar compras de madrugada, em sequência ou repetidas em poucos minutos.

A mesma conta não pode ser cadastrada duas vezes. Para excluir uma conta, use **Remover esta conta**; os alertas dela também são apagados.

## 4. Conexões

1. Clique em **Conectar instituição**, escolha o banco, leia e marque a autorização.
2. Clique em **Autorizar e conectar**.

![Conexões](img/conexoes.png)

| Botão | O que faz |
|---|---|
| Sincronizar | Busca e analisa movimentações novas |
| Desconectar | Cancela a autorização; você escolhe se apaga as contas e os alertas |
| Apagar | Remove da lista uma conexão encerrada ou que falhou, com contas, alertas e histórico |

**Bancos de demonstração:**

| Banco | O que simula |
|---|---|
| Banco Azul / Fintech Verde | Conexão normal, com autorização de 90 dias |
| Banco Azul, consentimento de 2 min | Autorização que vence rápido, para ver o que acontece quando ela expira |
| Banco Indisponível | Banco fora do ar: a conexão falha de propósito |

## 5. Alertas

- **Suspeita** (vermelho): vários sinais fortes juntos. Verifique primeiro.
- **Anomalia** (amarelo): foge do padrão, com poucos sinais.

Clique em um alerta para ver os fatores, os pontos de cada um e o que fazer.

![Detalhe do alerta](img/alerta-detalhe.png)

| Opção | Quando usar |
|---|---|
| Reconheço esta movimentação | Foi você. O ORLESS passa a dar menos peso a esse estabelecimento |
| Não reconheço / contestei | Não foi você. **Fale também com o banco:** o ORLESS não bloqueia cartão nem contesta por você |
| O banco confirmou a fraude | Só depois da confirmação do banco |
| Reabrir | Volta o alerta para "em aberto" |

## 6. Configurações

- **Privacidade:** ver o que é guardado, exportar seus dados, apagar alertas e perfis ou excluir a conta.
- **Consentimentos:** histórico das autorizações.
- **Segurança:** trocar a senha e sair.

## 7. Dúvidas comuns

| Situação | O que fazer |
|---|---|
| O site demora no primeiro acesso | O servidor pode estar "acordando". Aguarde e clique em **Tentar novamente** |
| "Esta conta já está cadastrada" | Selecione a conta existente na lista |
| "Você já está conectado a esta instituição" | Use a conexão atual ou desconecte antes |
| Nenhum alerta apareceu | Pode não haver nada fora do padrão, ou faltar histórico: são necessárias pelo menos 10 saídas |
| Linhas rejeitadas | Abra "linha(s) com problema" no resultado; datas futuras e valores zerados são ignorados |
| Esqueci a senha | A recuperação de senha ainda não existe nesta versão |
