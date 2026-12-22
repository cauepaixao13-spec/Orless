import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { isOffline } from '../core/errors';
import { CLASS_LABEL, STATUS_LABEL } from '../core/labels';
import { Alert, AlertClass, AlertStatus, Paged } from '../core/models';
import { Icon } from '../shared/icon';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-alerts',
  imports: [CurrencyPipe, DatePipe, RouterLink, Icon, StateBlock],
  template: `
    <header class="page-head">
      <div><h1>Central de alertas</h1><p class="page-sub">Movimentações que fugiram do seu padrão, com o motivo de cada uma.</p></div>
    </header>

    <div class="toolbar">
      <div class="tabs" role="tablist">
        @for (t of tabs; track t.value) {
          <button type="button" role="tab" class="tab" [class.active]="status() === t.value" [attr.aria-selected]="status() === t.value" (click)="setStatus(t.value)">{{ t.label }}</button>
        }
      </div>
      <div class="field inline">
        <label for="cls" class="sr-only">Classificação</label>
        <select id="cls" class="select" [value]="classification()" (change)="setClass($any($event.target).value)">
          <option value="">Todas as classificações</option>
          <option value="Suspicion">Suspeita</option>
          <option value="Anomaly">Anomalia</option>
        </select>
      </div>
    </div>

    <div class="legend small muted">
      <span><span class="risk-dot risk-high"></span> <strong>Suspeita</strong>: vários sinais fortes combinados</span>
      <span><span class="risk-dot risk-med"></span> <strong>Anomalia</strong>: foge do padrão, com poucos sinais</span>
      <span>O ORLESS nunca marca algo como fraude confirmada.</span>
    </div>

    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando alertas…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" text="Verifique sua internet e tente de novo." actionLabel="Tentar novamente" (action)="reload()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar os alertas" actionLabel="Tentar novamente" (action)="reload()" /> }
      @case ('ready') {
        @if (data(); as p) {
          @if (p.items.length === 0) {
            <app-state kind="empty"
              [title]="status() === 'Open' ? 'Nenhum alerta em aberto' : 'Nenhum alerta neste filtro'"
              text="Quando uma movimentação fugir do seu padrão, ela aparece aqui com a explicação." />
          }
          <ul class="card-list">
            @for (a of p.items; track a.id) {
              <li>
                <a class="card alert-card" [routerLink]="['/alerts', a.id]">
                  <span [class]="'risk-bar ' + (a.classification === 'Suspicion' ? 'risk-high' : 'risk-med')"></span>
                  <div class="alert-main">
                    <div class="chips">
                      <span [class]="'chip ' + (a.classification === 'Suspicion' ? 'chip-red' : 'chip-amber')">{{ cls[a.classification] }}</span>
                      @if (a.status !== 'Open') { <span class="chip chip-gray">{{ st[a.status] }}</span> }
                      @if (a.isDemo) { <span class="chip chip-blue">Simulado</span> }
                    </div>
                    <strong>{{ a.title }}</strong>
                    <span class="muted small">{{ a.merchantLabel }} · {{ a.accountName }} · {{ a.occurredAt | date: 'dd/MM/yyyy HH:mm' : 'UTC' }}@if (a.relatedCount > 1) { · {{ a.relatedCount }} movimentações }</span>
                  </div>
                  <div class="alert-side"><span class="amount">{{ a.amount | currency: 'BRL' }}</span><span class="muted small">pontuação {{ a.score }}</span></div>
                  <app-icon name="arrow" [size]="18" />
                </a>
              </li>
            }
          </ul>
          @if (p.total > p.pageSize) {
            <div class="pager">
              <button type="button" class="btn btn-ghost btn-sm" [disabled]="page() <= 1" (click)="page.set(page() - 1)">Anterior</button>
              <span class="muted small">Página {{ p.page }} de {{ pages(p) }} · {{ p.total }} alertas</span>
              <button type="button" class="btn btn-ghost btn-sm" [disabled]="page() >= pages(p)" (click)="page.set(page() + 1)">Próxima</button>
            </div>
          }
        }
      }
    }
  `,
})
export class AlertsPage {
  private readonly api = inject(ApiService);

  protected readonly cls = CLASS_LABEL;
  protected readonly st = STATUS_LABEL;
  protected readonly tabs: { value: AlertStatus | ''; label: string }[] = [
    { value: 'Open', label: 'Em aberto' }, { value: 'Recognized', label: 'Reconhecidos' },
    { value: 'Disputed', label: 'Contestados' }, { value: 'ConfirmedFraud', label: 'Fraude confirmada' }, { value: '', label: 'Todos' },
  ];

  protected readonly status = signal<AlertStatus | ''>('Open');
  protected readonly classification = signal<AlertClass | ''>('');
  protected readonly page = signal(1);
  protected readonly reloadTick = signal(0);
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly data = signal<Paged<Alert> | null>(null);

  constructor() {
    effect(onCleanup => {
      const status = this.status(), classification = this.classification(), page = this.page();
      this.reloadTick();
      this.state.set('loading');
      const request = untracked(() => this.api.alerts({ status, classification, page }).subscribe({
        next: d => { this.data.set(d); this.state.set('ready'); },
        error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
      }));
      onCleanup(() => request.unsubscribe()); // descarta a resposta de um filtro que já mudou
    });
  }

  protected pages(p: Paged<Alert>): number { return Math.max(1, Math.ceil(p.total / p.pageSize)); }
  protected reload(): void { this.reloadTick.update(n => n + 1); }
  protected setStatus(v: AlertStatus | ''): void { this.status.set(v); this.page.set(1); }
  protected setClass(v: string): void { this.classification.set(v as AlertClass | ''); this.page.set(1); }
}
