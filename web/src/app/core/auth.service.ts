import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { API_URL } from './config';
import { AuthResponse } from './models';

const STORAGE_KEY = 'orless.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _session = signal<AuthResponse | null>(this.load());

  readonly session = this._session.asReadonly();

  /** Método, e não computed: o resultado muda com o relógio, e um computed ficaria em cache após a sessão expirar. */
  isLoggedIn(): boolean {
    const s = this._session();
    return !!s && new Date(s.expiresAt).getTime() > Date.now();
  }

  token(): string | null {
    return this.isLoggedIn() ? this._session()!.token : null;
  }

  login(email: string, password: string) {
    return this.http
      .post<AuthResponse>(`${API_URL}/api/auth/login`, { email, password })
      .pipe(tap(r => this.store(r)));
  }

  register(name: string, email: string, password: string) {
    return this.http
      .post<AuthResponse>(`${API_URL}/api/auth/register`, { name, email, password })
      .pipe(tap(r => this.store(r)));
  }

  logout(): void {
    try { sessionStorage.removeItem(STORAGE_KEY); } catch { /* armazenamento indisponível */ }
    this._session.set(null);
    void this.router.navigate(['/login']);
  }

  private store(response: AuthResponse): void {
    // sessionStorage: a sessão some ao fechar a aba (menor exposição que localStorage).
    try { sessionStorage.setItem(STORAGE_KEY, JSON.stringify(response)); } catch { /* ignora */ }
    this._session.set(response);
  }

  private load(): AuthResponse | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as AuthResponse) : null;
    } catch {
      return null;
    }
  }
}
