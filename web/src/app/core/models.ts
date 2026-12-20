export type RiskLevel = 'Medium' | 'High';
export type AlertClass = 'Anomaly' | 'Suspicion';
export type AlertStatus = 'Open' | 'Recognized' | 'Disputed' | 'ConfirmedFraud';
export type AccountType = 'CreditCard' | 'DebitCard' | 'CheckingAccount';
export type ConnectionStatus = 'Pending' | 'Active' | 'Expired' | 'Revoked' | 'Error' | 'ProviderUnavailable';
export type SecurityIndicator = 'Calm' | 'Review' | 'Attention';

export interface AuthResponse { token: string; expiresAt: string; name: string; email: string; }

export interface ProfileSummary {
  monitoredDebits: number; lastEventAt: string | null; typicalMin: number; typicalMax: number;
  nightSharePct: number; knownMerchants: number;
}

export interface Account {
  id: string; name: string; institutionName: string; last4: string | null; type: AccountType; isDemo: boolean;
  connectionId: string | null; createdAt: string; openAlerts: number; profile: ProfileSummary | null;
}

export interface CreateAccountRequest { name: string; institutionName: string; last4: string | null; type: AccountType; }

export interface ParseError { line: number; message: string; }

export interface ImportOutcome {
  rowsRead: number; rejected: number; analyzed: number; alertsCreated: number; alertsAlreadyKnown: number;
  profileUpdated: boolean; debitsMergedIntoProfile: number; fileStored: boolean; message: string; errors: ParseError[];
}

export interface Reason { ruleCode: string; points: number; message: string; }

export interface Alert {
  id: string; accountId: string; accountName: string; occurredAt: string; merchantLabel: string; amount: number;
  score: number; level: RiskLevel; classification: AlertClass; status: AlertStatus; title: string; explanation: string;
  relatedCount: number; isDemo: boolean; reasons: Reason[]; notice: string; createdAt: string;
}

export interface Paged<T> { items: T[]; page: number; pageSize: number; total: number; }

export interface GuidanceStep { title: string; description: string; }
export interface Guidance { title: string; notice: string; steps: GuidanceStep[]; }

export interface InstitutionItem { code: string; name: string; isDemo: boolean; }
export interface InstitutionGroup { providerCode: string; providerName: string; isDemo: boolean; institutions: InstitutionItem[]; }

export interface ConnectionAccount { id: string; name: string; type: AccountType; }

export interface Connection {
  id: string; providerCode: string; institutionName: string; status: ConnectionStatus; isDemo: boolean; permissions: string;
  consentExpiresAt: string | null; lastSyncAt: string | null; lastSyncStatus: string | null; lastError: string | null;
  createdAt: string; revokedAt: string | null; accounts: ConnectionAccount[];
}

export interface ConsentEvent { type: string; detail: string | null; createdAt: string; }

export interface SyncOutcome { status: ConnectionStatus; message: string; accountsSynced: number; transactionsAnalyzed: number; alertsCreated: number; }

export interface DailyPoint { date: string; debits: number; outflow: number; alerts: number; }

export interface DashboardConnection {
  id: string; institutionName: string; status: ConnectionStatus; isDemo: boolean; lastSyncAt: string | null; consentExpiresAt: string | null;
}

export interface Dashboard {
  accounts: number; activeConnections: number; monitoredDebits: number; outflow30Days: number;
  openAlerts: number; openSuspicions: number; openAnomalies: number; recognized: number; disputed: number; confirmedFraud: number;
  indicator: SecurityIndicator; indicatorMessage: string; hasDemoData: boolean;
  connections: DashboardConnection[]; activity: DailyPoint[]; recentAlerts: Alert[];
}

export interface PrivacyPolicy {
  stored: string[]; notStored: string[];
  retention: { alertDays: number; disputedAlertDays: number; auditLogDays: number };
  revocation: string; notes: string;
}
