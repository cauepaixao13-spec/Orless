import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { Icon, IconName } from './icon';
import { Logo } from './logo';

interface NavItem { path: string; label: string; icon: IconName; mobile: boolean; }

@Component({
  selector: 'app-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, Logo],
  template: `
    <div class="app">
      <aside class="sidebar">
        <a class="sidebar-brand" routerLink="/dashboard" aria-label="ORLESS: visão geral"><app-logo [size]="30" /></a>
        <nav class="nav" aria-label="Principal">
          @for (item of items; track item.path) {
            <a [routerLink]="item.path" routerLinkActive="active"><app-icon [name]="item.icon" /> <span>{{ item.label }}</span></a>
          }
        </nav>
        <div class="sidebar-foot">
          <div class="user-chip">
            <span class="avatar" aria-hidden="true">{{ initial() }}</span>
            <span class="user-meta"><strong>{{ auth.session()?.name }}</strong><small>{{ auth.session()?.email }}</small></span>
          </div>
          <button type="button" class="nav-logout" (click)="auth.logout()"><app-icon name="logout" /> Sair</button>
          <p class="sidebar-note">Alertas são indícios, não confirmação de fraude.</p>
        </div>
      </aside>

      <main class="main"><router-outlet /></main>

      <nav class="bottom-nav" aria-label="Principal (celular)">
        @for (item of mobileItems; track item.path) {
          <a [routerLink]="item.path" routerLinkActive="active"><app-icon [name]="item.icon" [size]="22" /><span>{{ item.label }}</span></a>
        }
      </nav>
    </div>
  `,
})
export class Layout {
  protected readonly auth = inject(AuthService);

  protected readonly items: NavItem[] = [
    { path: '/dashboard', label: 'Visão geral', icon: 'grid', mobile: true },
    { path: '/connections', label: 'Conexões', icon: 'link', mobile: true },
    { path: '/alerts', label: 'Alertas', icon: 'bell', mobile: true },
    { path: '/import', label: 'Importar extrato', icon: 'upload', mobile: true },
    { path: '/guidance', label: 'Orientações', icon: 'book', mobile: false },
    { path: '/settings', label: 'Configurações', icon: 'sliders', mobile: true },
  ];
  protected readonly mobileItems = this.items.filter(i => i.mobile).map(i => ({ ...i, label: i.label.replace('Importar extrato', 'Importar') }));

  protected initial(): string { return (this.auth.session()?.name ?? '?').trim().charAt(0).toUpperCase(); }
}
