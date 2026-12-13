import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from './config';
import {
  Account, Alert, AlertStatus, AnalysisSummary, CreateAccountRequest, Dashboard, Guidance,
  ImportResult, Paged, RiskLevel, Transaction,
} from './models';

export interface AlertFilters {
  accountId?: string; level?: RiskLevel | ''; status?: AlertStatus | ''; page?: number; pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly url = (path: string) => `${API_URL}${path}`;

  accounts() { return this.http.get<Account[]>(this.url('/api/accounts')); }
  account(id: string) { return this.http.get<Account>(this.url(`/api/accounts/${id}`)); }
  createAccount(body: CreateAccountRequest) { return this.http.post<Account>(this.url('/api/accounts'), body); }
  deleteAccount(id: string) { return this.http.delete<void>(this.url(`/api/accounts/${id}`)); }

  transactions(accountId: string, page: number, pageSize = 20) {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<Paged<Transaction>>(this.url(`/api/accounts/${accountId}/transactions`), { params });
  }

  importCsv(accountId: string, file: File) {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<ImportResult>(this.url(`/api/accounts/${accountId}/transactions/import`), form);
  }

  analyze(accountId: string) {
    return this.http.post<AnalysisSummary>(this.url(`/api/accounts/${accountId}/analyze`), {});
  }

  alerts(filters: AlertFilters) {
    let params = new HttpParams().set('page', filters.page ?? 1).set('pageSize', filters.pageSize ?? 10);
    if (filters.accountId) params = params.set('accountId', filters.accountId);
    if (filters.level) params = params.set('level', filters.level);
    if (filters.status) params = params.set('status', filters.status);
    return this.http.get<Paged<Alert>>(this.url('/api/alerts'), { params });
  }

  alert(id: string) { return this.http.get<Alert>(this.url(`/api/alerts/${id}`)); }

  setAlertStatus(id: string, status: AlertStatus) {
    return this.http.patch<Alert>(this.url(`/api/alerts/${id}/status`), { status });
  }

  alertGuidance(id: string) { return this.http.get<Guidance>(this.url(`/api/alerts/${id}/guidance`)); }
  guidance() { return this.http.get<Guidance>(this.url('/api/guidance')); }

  dashboard(accountId?: string) {
    let params = new HttpParams();
    if (accountId) params = params.set('accountId', accountId);
    return this.http.get<Dashboard>(this.url('/api/dashboard'), { params });
  }
}
