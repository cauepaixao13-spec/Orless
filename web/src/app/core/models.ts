export type RiskLevel = 'Medium' | 'High';
export type AlertStatus = 'Open' | 'Recognized' | 'Disputed';
export type AccountType = 'CreditCard' | 'DebitCard' | 'CheckingAccount';
export type SecurityIndicator = 'Calm' | 'Review' | 'Attention';

export interface AuthResponse { token: string; expiresAt: string; name: string; email: string; }

export interface Account {
  id: string; name: string; institutionName: string; last4: string | null;
  type: AccountType; createdAt: string; transactionCount: number;
}

export interface CreateAccountRequest {
  name: string; institutionName: string; last4: string | null; type: AccountType;
}

export interface Transaction { id: string; occurredAt: string; description: string; amount: number; }

export interface Paged<T> { items: T[]; page: number; pageSize: number; total: number; }

export interface ParseError { line: number; message: string; }

export interface ImportResult { imported: number; duplicates: number; rejected: number; errors: ParseError[]; }

export interface AnalysisSummary {
  transactionsAnalyzed: number; alertsCreated: number; alertsUpdated: number;
  alertsRemoved: number; openAlerts: number;
}

export interface Reason { ruleCode: string; points: number; message: string; }

export interface Alert {
  id: string; accountId: string; accountName: string; transactionId: string;
  occurredAt: string; description: string; amount: number;
  score: number; level: RiskLevel; status: AlertStatus; title: string; relatedCount: number;
  reasons: Reason[]; notice: string;
}

export interface GuidanceStep { title: string; description: string; }
export interface Guidance { title: string; notice: string; steps: GuidanceStep[]; }

export interface DailyPoint { date: string; outflow: number; alertCount: number; }

export interface Dashboard {
  accounts: number; transactions: number; totalOutflow: number; totalInflow: number;
  openAlerts: number; openHigh: number; openMedium: number; recognized: number; disputed: number;
  indicator: SecurityIndicator; indicatorMessage: string;
  last30Days: DailyPoint[]; topAlerts: Alert[];
}
