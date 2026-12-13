import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { LEVEL_LABEL } from '../core/labels';
import { Account, Dashboard } from '../core/models';

interface Bar { x: number; y: number; w: number; h: number; hasAlert: boolean; tip: string; }

const CHART_W = 720;
const CHART_H = 170;

@Component({
  selector: 'app-dashboard',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <div class="page-head">
      <h1>Resumo</h1>
      <div>
        <label for="acc" class="sr-only">Conta</label>
        <select id="acc" (change)="onAccountChange($event)">
          <option value="">Todas as contas</option>
          @for (a of accounts(); track a.id) { <option [value]="a.id">{{ a.name }}</option> }
        </select>
      </div>
    </div>

    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

    @if (data(); as d) {
      <section class="banner" [class]="'banner ' + d.indicator.toLowerCase()" aria-live="polite">
        <strong>
          @switch (d.indicator) {
            @case ('Attention') { Atenção }
            @case ('Review') { Revisar }
            @default { Tranquilo }
          }
        </strong>
        <span>{{ d.indicatorMessage }}</span>
      </section>

      @if (d.transactions === 0) {
        <section class="card empty">
          <p>Ainda não há movimentações. Cadastre uma conta e importe um extrato CSV para começar.</p>
          <a class="btn primary" routerLink="/accounts">Ir para Contas</a>
        </section>
      }

      <section class="kpis">
        <div class="card kpi"><span class="muted">Contas</span><strong>{{ d.accounts }}</strong></div>
        <div class="card kpi"><span class="muted">Transações</span><strong>{{ d.transactions }}</strong></div>
        <div class="card kpi"><span class="muted">Saídas</span><strong>{{ d.totalOutflow | currency:'BRL' }}</strong></div>
        <div class="card kpi"><span class="muted">Alertas em aberto</span><strong>{{ d.openAlerts }}</strong>
          <small class="muted">{{ d.openHigh }} alto · {{ d.openMedium }} médio</small></div>
        <div class="card kpi"><span class="muted">Reconhecidos</span><strong>{{ d.recognized }}</strong></div>
        <div class="card kpi"><span class="muted">Contestados</span><strong>{{ d.disputed }}</strong></div>
      </section>

      @if (bars().length) {
        <section class="card">
          <h2>Saídas dos últimos 30 dias</h2>
          <div class="chart-wrap">
            <svg [attr.viewBox]="'0 0 ' + chartW + ' ' + (chartH + 22)" role="img"
                 aria-label="Gráfico de barras com as saídas diárias; barras em destaque têm alerta">
              @for (b of bars(); track $index) {
                <rect [attr.x]="b.x" [attr.y]="b.y" [attr.width]="b.w" [attr.height]="b.h" rx="2"
                      [class]="b.hasAlert ? 'bar alert' : 'bar'"><title>{{ b.tip }}</title></rect>
              }
              <text x="0" [attr.y]="chartH + 16" class="axis">{{ d.last30Days[0].date | date:'dd/MM' }}</text>
              <text [attr.x]="chartW" [attr.y]="chartH + 16" text-anchor="end" class="axis">{{ d.last30Days[d.last30Days.length - 1].date | date:'dd/MM' }}</text>
            </svg>
          </div>
          <p class="muted small"><span class="dot alert"></span> Dia com alerta &nbsp; <span class="dot"></span> Dia sem alerta</p>
        </section>
      }

      <section class="card">
        <h2>Principais alertas em aberto</h2>
        @if (d.topAlerts.length === 0) {
          <p class="muted">Nenhum alerta em aberto. Se importou um extrato, execute a análise na página da conta.</p>
        }
        <ul class="list">
          @for (a of d.topAlerts; track a.id) {
            <li>
              <a [routerLink]="['/alerts', a.id]" class="row">
                <span [class]="'badge ' + a.level.toLowerCase()">{{ levelLabel[a.level] }} · {{ a.score }}</span>
                <span class="grow"><strong>{{ a.title }}</strong><br>
                  <span class="muted small">{{ a.description }} · {{ a.occurredAt | date:'dd/MM/yyyy HH:mm':'UTC' }}</span></span>
                <span class="amount">{{ a.amount | currency:'BRL' }}</span>
              </a>
            </li>
          }
        </ul>
        <p class="muted small">Pontuação de risco é um indício a ser verificado, não uma confirmação de fraude.</p>
      </section>
    } @else if (loading()) {
      <p class="muted">Carregando…</p>
    }
  `,
})
export class DashboardPage {
  private readonly api = inject(ApiService);

  protected readonly chartW = CHART_W;
  protected readonly chartH = CHART_H;
  protected readonly levelLabel = LEVEL_LABEL;

  protected readonly accounts = signal<Account[]>([]);
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  private accountId = '';

  protected readonly bars = computed<Bar[]>(() => {
    const points = this.data()?.last30Days ?? [];
    if (!points.length) return [];
    const max = Math.max(...points.map(p => p.outflow), 1);
    const slot = CHART_W / points.length;
    return points.map((p, i) => {
      const h = p.outflow > 0 ? Math.max((p.outflow / max) * (CHART_H - 8), 3) : 0;
      const money = p.outflow.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
      const day = p.date.split('-').reverse().join('/');
      return {
        x: i * slot + 2, w: Math.max(slot - 4, 2), h, y: CHART_H - h,
        hasAlert: p.alertCount > 0,
        tip: `${day}: ${money}${p.alertCount ? ` · ${p.alertCount} alerta(s)` : ''}`,
      };
    });
  });

  constructor() {
    this.api.accounts().subscribe({ next: a => this.accounts.set(a) });
    this.load();
  }

  protected onAccountChange(event: Event): void {
    this.accountId = (event.target as HTMLSelectElement).value;
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.dashboard(this.accountId || undefined).subscribe({
      next: d => { this.data.set(d); this.loading.set(false); },
      error: (err: unknown) => { this.error.set(errorMessage(err)); this.loading.set(false); },
    });
  }
}
