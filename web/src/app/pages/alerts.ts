import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { LEVEL_LABEL, STATUS_LABEL } from '../core/labels';
import { Account, Alert, AlertStatus, Paged, RiskLevel } from '../core/models';

@Component({
  selector: 'app-alerts',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <div class="page-head"><h1>Central de alertas</h1></div>

    <section class="card filters">
      <div><label for="fa">Conta</label>
        <select id="fa" (change)="setAccount($event)">
          <option value="">Todas</option>
          @for (a of accounts(); track a.id) { <option [value]="a.id" [selected]="a.id === accountFilter()">{{ a.name }}</option> }
        </select></div>
      <div><label for="fl">Risco</label>
        <select id="fl" (change)="setLevel($event)">
          <option value="">Todos</option><option value="High">Alto</option><option value="Medium">Médio</option>
        </select></div>
      <div><label for="fs">Status</label>
        <select id="fs" (change)="setStatus($event)">
          <option value="">Todos</option><option value="Open">Em aberto</option>
          <option value="Recognized">Reconhecidos</option><option value="Disputed">Contestados</option>
        </select></div>
    </section>

    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

    <section class="card">
      @if (data(); as p) {
        @if (p.items.length === 0) { <p class="muted">Nenhum alerta com esses filtros.</p> }
        <ul class="list">
          @for (a of p.items; track a.id) {
            <li>
              <a [routerLink]="['/alerts', a.id]" class="row">
                <span [class]="'badge ' + a.level.toLowerCase()">{{ levelLabel[a.level] }} · {{ a.score }}</span>
                <span class="grow"><strong>{{ a.title }}</strong><br>
                  <span class="muted small">{{ a.accountName }} · {{ a.description }} · {{ a.occurredAt | date:'dd/MM/yyyy HH:mm':'UTC' }}
                    @if (a.relatedCount > 1) { · {{ a.relatedCount }} transações }</span></span>
                <span class="status">{{ statusLabel[a.status] }}</span>
                <span class="amount">{{ a.amount | currency:'BRL' }}</span>
              </a>
            </li>
          }
        </ul>
        <div class="pager">
          <button type="button" class="btn" [disabled]="page() <= 1" (click)="page.set(page() - 1)">Anterior</button>
          <span class="muted">Página {{ p.page }} de {{ pages(p) }} · {{ p.total }} alertas</span>
          <button type="button" class="btn" [disabled]="page() >= pages(p)" (click)="page.set(page() + 1)">Próxima</button>
        </div>
      } @else { <p class="muted">Carregando…</p> }
      <p class="muted small">Pontuação de risco é um indício a ser verificado, não uma confirmação de fraude.</p>
    </section>
  `,
})
export class AlertsPage {
  private readonly api = inject(ApiService);

  /** Preenchido pelo parâmetro de rota ?accountId=... (component input binding). */
  readonly accountId = input<string>();

  protected readonly levelLabel = LEVEL_LABEL;
  protected readonly statusLabel = STATUS_LABEL;

  protected readonly accounts = signal<Account[]>([]);
  protected readonly accountFilter = signal('');
  protected readonly level = signal<RiskLevel | ''>('');
  protected readonly status = signal<AlertStatus | ''>('');
  protected readonly page = signal(1);
  protected readonly data = signal<Paged<Alert> | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.api.accounts().subscribe({ next: a => this.accounts.set(a) });
    effect(() => { this.accountFilter.set(this.accountId() ?? ''); });
    effect(() => {
      this.api.alerts({
        accountId: this.accountFilter(), level: this.level(), status: this.status(), page: this.page(),
      }).subscribe({
        next: d => { this.data.set(d); this.error.set(null); },
        error: (err: unknown) => this.error.set(errorMessage(err)),
      });
    });
  }

  protected pages(p: Paged<Alert>): number { return Math.max(1, Math.ceil(p.total / p.pageSize)); }

  protected setAccount(e: Event): void { this.accountFilter.set((e.target as HTMLSelectElement).value); this.page.set(1); }
  protected setLevel(e: Event): void { this.level.set((e.target as HTMLSelectElement).value as RiskLevel | ''); this.page.set(1); }
  protected setStatus(e: Event): void { this.status.set((e.target as HTMLSelectElement).value as AlertStatus | ''); this.page.set(1); }
}
