import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from './config';
import {
  Account, Alert, AlertClass, AlertStatus, Connection, ConsentEvent, CreateAccountRequest, Dashboard, Guidance,
  ImportOutcome, InstitutionGroup, Paged, PrivacyPolicy, SyncOutcome,
} from './models';

export interface AlertFilters { status?: AlertStatus | ''; classification?: AlertClass | ''; accountId?: string; page?: number; pageSize?: number; }

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly url = (path: string) => `${API_URL}${path}`;

  dashboard() { return this.http.get<Dashboard>(this.url('/api/dashboard')); }

  // contas (importação manual)
  accounts() { return this.http.get<Account[]>(this.url('/api/accounts')); }
  createAccount(body: CreateAccountRequest) { return this.http.post<Account>(this.url('/api/accounts'), body); }
  deleteAccount(id: string) { return this.http.delete<void>(this.url(`/api/accounts/${id}`)); }

  importFile(accountId: string, file: File, learn: boolean) {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<ImportOutcome>(this.url(`/api/accounts/${accountId}/import`), form, { params: new HttpParams().set('learn', learn) });
  }

  // conexões
  institutions() { return this.http.get<InstitutionGroup[]>(this.url('/api/connections/institutions')); }
  connections() { return this.http.get<Connection[]>(this.url('/api/connections')); }
  createConnection(providerCode: string, institutionCode: string, permissions: string[]) {
    return this.http.post<Connection>(this.url('/api/connections'), { providerCode, institutionCode, permissions });
  }
  syncConnection(id: string) { return this.http.post<SyncOutcome>(this.url(`/api/connections/${id}/sync`), {}); }
  revokeConnection(id: string, deleteData: boolean) {
    return this.http.delete<void>(this.url(`/api/connections/${id}`), { params: new HttpParams().set('deleteData', deleteData) });
  }
  deleteConnection(id: string) { return this.http.delete<void>(this.url(`/api/connections/${id}/permanent`)); }
  connectionEvents(id: string) { return this.http.get<ConsentEvent[]>(this.url(`/api/connections/${id}/events`)); }

  // alertas
  alerts(f: AlertFilters) {
    let params = new HttpParams().set('page', f.page ?? 1).set('pageSize', f.pageSize ?? 8);
    if (f.status) params = params.set('status', f.status);
    if (f.classification) params = params.set('classification', f.classification);
    if (f.accountId) params = params.set('accountId', f.accountId);
    return this.http.get<Paged<Alert>>(this.url('/api/alerts'), { params });
  }
  alert(id: string) { return this.http.get<Alert>(this.url(`/api/alerts/${id}`)); }
  setAlertStatus(id: string, status: AlertStatus) { return this.http.patch<Alert>(this.url(`/api/alerts/${id}/status`), { status }); }
  alertGuidance(id: string) { return this.http.get<Guidance>(this.url(`/api/alerts/${id}/guidance`)); }
  guidance() { return this.http.get<Guidance>(this.url('/api/guidance')); }

  // privacidade e segurança
  privacyPolicy() { return this.http.get<PrivacyPolicy>(this.url('/api/privacy/policy')); }
  exportData() { return this.http.get<unknown>(this.url('/api/privacy/export')); }
  deleteDerivedData() { return this.http.delete<void>(this.url('/api/privacy/data')); }
  deleteAccountWithPassword(password: string) { return this.http.request<void>('DELETE', this.url('/api/privacy/account'), { body: { password } }); }
  changePassword(currentPassword: string, newPassword: string) {
    return this.http.post<void>(this.url('/api/auth/change-password'), { currentPassword, newPassword });
  }
}
