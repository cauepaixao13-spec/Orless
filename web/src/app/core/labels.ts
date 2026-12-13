import { AccountType, AlertStatus, RiskLevel } from './models';

export const LEVEL_LABEL: Record<RiskLevel, string> = { Medium: 'Risco médio', High: 'Risco alto' };

export const STATUS_LABEL: Record<AlertStatus, string> = {
  Open: 'Em aberto', Recognized: 'Reconhecido', Disputed: 'Contestado',
};

export const ACCOUNT_TYPE_LABEL: Record<AccountType, string> = {
  CreditCard: 'Cartão de crédito', DebitCard: 'Cartão de débito', CheckingAccount: 'Conta corrente',
};
