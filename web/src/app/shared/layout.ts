import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <header class="topbar">
      <a class="brand" routerLink="/dashboard" aria-label="OR- início">OR<span>-</span></a>
      <nav aria-label="Principal">
        <a routerLink="/dashboard" routerLinkActive="active">Resumo</a>
        <a routerLink="/accounts" routerLinkActive="active">Contas</a>
        <a routerLink="/alerts" routerLinkActive="active">Alertas</a>
        <a routerLink="/guidance" routerLinkActive="active">Orientações</a>
      </nav>
      <div class="user">
        <span class="muted">{{ auth.session()?.name }}</span>
        <button type="button" class="btn ghost" (click)="auth.logout()">Sair</button>
      </div>
    </header>
    <main class="container"><router-outlet /></main>
    <footer class="footer muted">
      Projeto acadêmico (SENAI Bahia). Alertas são indícios, não confirmação de fraude.
    </footer>
  `,
})
export class Layout {
  protected readonly auth = inject(AuthService);
}
