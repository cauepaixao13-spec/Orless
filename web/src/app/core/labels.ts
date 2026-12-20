import { AccountType, AlertClass, AlertStatus, ConnectionStatus, RiskLevel } from './models';

export const CLASS_LABEL: Record<AlertClass, string> = { Anomaly: 'Anomalia', Suspicion: 'Suspeita' };
export const CLASS_HINT: Record<AlertClass, string> = {
  Anomaly: 'Foge do seu padrão, mas com poucos sinais combinados.',
  Suspicion: 'Vários sinais fortes combinados. Merece verificação prioritária.',
};
export const LEVEL_LABEL: Record<RiskLevel, string> = { Medium: 'Risco médio', High: 'Risco alto' };

export const STATUS_LABEL: Record<AlertStatus, string> = {
  Open: 'Em aberto', Recognized: 'Reconhecido', Disputed: 'Contestado', ConfirmedFraud: 'Fraude confirmada (informada por você)',
};

export const ACCOUNT_TYPE_LABEL: Record<AccountType, string> = {
  CreditCard: 'Cartão de crédito', DebitCard: 'Cartão de débito', CheckingAccount: 'Conta corrente',
};

export const CONNECTION_STATUS: Record<ConnectionStatus, { label: string; tone: 'green' | 'amber' | 'red' | 'gray' | 'blue' }> = {
  Pending: { label: 'Aguardando', tone: 'blue' },
  Active: { label: 'Ativa', tone: 'green' },
  Expired: { label: 'Consentimento expirado', tone: 'amber' },
  Revoked: { label: 'Revogada', tone: 'gray' },
  Error: { label: 'Erro', tone: 'red' },
  ProviderUnavailable: { label: 'Provedor indisponível', tone: 'amber' },
};

export const RULE_LABEL: Record<string, string> = {
  VALOR_ATIPICO: 'Valor fora do padrão',
  HORARIO_INCOMUM: 'Horário incomum',
  RAJADA: 'Sequência de compras',
  TESTE_DE_CARTAO: 'Padrão de teste de cartão',
  COBRANCA_REPETIDA: 'Cobrança repetida',
  POSSIVEL_INTERNACIONAL: 'Possível compra internacional',
  NOVO_ESTABELECIMENTO: 'Estabelecimento novo',
  TRANSFERENCIA_NOVO_DESTINO: 'Destino de transferência novo',
  REAJUSTE_RECORRENTE: 'Cobrança recorrente diferente',
  ESTABELECIMENTO_RECONHECIDO: 'Você já reconheceu este estabelecimento',
};

export const PERMISSION_LABEL: Record<string, string> = {
  ACCOUNTS_READ: 'Contas (leitura)',
  CARDS_READ: 'Cartões (leitura)',
  TRANSACTIONS_READ: 'Transações (leitura)',
};

export const EVENT_LABEL: Record<string, string> = {
  CONSENT_GRANTED: 'Consentimento concedido',
  CONSENT_REVOKED: 'Consentimento revogado',
  CONSENT_EXPIRED: 'Consentimento expirado',
  CONSENT_FAILED: 'Falha ao conceder consentimento',
};
