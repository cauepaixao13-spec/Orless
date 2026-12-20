import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { isOffline } from '../core/errors';
import { timeAgo } from '../core/format';
import { CLASS_LABEL, CONNECTION_STATUS } from '../core/labels';
import { Dashboard } from '../core/models';
import { ActivityChart } from '../shared/activity-chart';
import { Icon } from '../shared/icon';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-dashboard',
  imports: [CurrencyPipe, DatePipe, RouterLink, Icon, StateBlock, ActivityChart],
  template: `
    <header class="page-head">
      <div><h1>Visão geral</h1><p class="page-sub">Como está o monitoramento das suas movimentações.</p></div>
      <button type="button" class="btn btn-ghost" (click)="load()" [disabled]="state() === 'loading'"><app-icon name="refresh" [size]="16" /> Atualizar</button>
    </header>

    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando seu painel…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" text="Não conseguimos falar com o servidor. Verifique sua internet." actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar" text="Ocorreu um erro ao buscar os dados do painel." actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('ready') {
        @if (data(); as d) {
          @if (d.hasDemoData) {
            <div class="banner banner-info"><app-icon name="info" [size]="18" /><span><strong>Dados simulados.</strong> Parte do que você vê vem de um provedor de demonstração, não de bancos reais.</span></div>
          }

          @if (d.accounts === 0) {
            <section class="card empty-hero">
              <div class="empty-hero-icon"><app-icon name="shield" [size]="30" /></div>
              <h2>Comece a monitorar</h2>
              <p class="muted">Conecte uma instituição (nesta versão, apenas um provedor simulado) ou envie um extrato CSV/OFX para uma análise pontual. Extratos são descartados após o processamento.</p>
              <div class="actions-row">
                <a class="btn btn-primary" routerLink="/connections"><app-icon name="link" [size]="16" /> Conectar instituição</a>
                <a class="btn btn-ghost" routerLink="/import"><app-icon name="upload" [size]="16" /> Importar extrato</a>
              </div>
            </section>
          } @else {
            <section class="banner" [class]="'banner ' + bannerClass(d)" aria-live="polite">
              <app-icon [name]="d.indicator === 'Calm' ? 'check' : 'warning'" [size]="20" />
              <div><strong>{{ indicatorTitle(d) }}</strong><span>{{ d.indicatorMessage }}</span></div>
            </section>

            <section class="grid-4">
              <div class="card stat"><span class="stat-label">Contas monitoradas</span><span class="stat-value">{{ d.accounts }}</span><span class="stat-sub">{{ d.activeConnections }} conexão(ões) ativa(s)</span></div>
              <div class="card stat"><span class="stat-label">Movimentações analisadas</span><span class="stat-value">{{ d.monitoredDebits }}</span><span class="stat-sub">somente em indicadores agregados</span></div>
              <div class="card stat"><span class="stat-label">Saídas (30 dias)</span><span class="stat-value">{{ d.outflow30Days | currency: 'BRL' }}</span><span class="stat-sub">monitoradas</span></div>
              <div class="card stat"><span class="stat-label">Alertas em aberto</span><span class="stat-value">{{ d.openAlerts }}</span><span class="stat-sub">{{ d.openSuspicions }} suspeita(s) · {{ d.openAnomalies }} anomalia(s)</span></div>
            </section>

            <section class="grid-main">
              <div class="card">
                <div class="card-head"><h2>Atividade monitorada</h2><span class="muted small">últimos 30 dias</span></div>
                @if (d.activity.length) { <app-activity-chart [points]="d.activity" /> }
                @else { <app-state kind="empty" title="Sem atividade ainda" text="A atividade aparece depois da primeira análise." /> }
              </div>

              <div class="card">
                <div class="card-head"><h2>Conexões</h2><a routerLink="/connections" class="link-sm">Gerenciar</a></div>
                @if (d.connections.length === 0) {
                  <p class="muted small">Nenhuma conexão. Você pode conectar uma instituição ou usar importação manual.</p>
                }
                <ul class="list">
                  @for (c of d.connections; track c.id) {
                    <li class="list-item">
                      <span class="list-icon"><app-icon name="bank" [size]="18" /></span>
                      <div class="grow"><strong>{{ c.institutionName }}</strong><span class="muted small">Última sincronização: {{ ago(c.lastSyncAt) }}</span></div>
                      <span [class]="'chip chip-' + status[c.status].tone">{{ status[c.status].label }}</span>
                    </li>
                  }
                </ul>
              </div>
            </section>

            <section class="card">
              <div class="card-head"><h2>Alertas recentes em aberto</h2><a routerLink="/alerts" class="link-sm">Ver todos</a></div>
              @if (d.recentAlerts.length === 0) {
                <app-state kind="empty" title="Nenhum alerta em aberto" text="Quando algo fugir do seu padrão, aparece aqui com a explicação." />
              }
              <ul class="list">
                @for (a of d.recentAlerts; track a.id) {
                  <li>
                    <a class="list-item list-link" [routerLink]="['/alerts', a.id]">
                      <span [class]="'risk-dot ' + (a.classification === 'Suspicion' ? 'risk-high' : 'risk-med')"></span>
                      <div class="grow">
                        <strong>{{ a.title }}</strong>
                        <span class="muted small">{{ a.merchantLabel }} · {{ a.occurredAt | date: 'dd/MM/yyyy HH:mm' : 'UTC' }}@if (a.isDemo) { · <em>simulado</em> }</span>
                      </div>
                      <span [class]="'chip ' + (a.classification === 'Suspicion' ? 'chip-red' : 'chip-amber')">{{ cls[a.classification] }} · {{ a.score }}</span>
                      <span class="amount">{{ a.amount | currency: 'BRL' }}</span>
                    </a>
                  </li>
                }
              </ul>
              <p class="hint">Pontuação de risco é um indício a ser verificado, não uma confirmação de fraude.</p>
            </section>
          }
        }
      }
    }
  `,
})
export class DashboardPage {
  private readonly api = inject(ApiService);

  protected readonly status = CONNECTION_STATUS;
  protected readonly cls = CLASS_LABEL;
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly data = signal<Dashboard | null>(null);

  constructor() { this.load(); }

  protected ago(iso: string | null): string { return timeAgo(iso); }

  protected bannerClass(d: Dashboard): string {
    return d.indicator === 'Attention' ? 'banner-danger' : d.indicator === 'Review' ? 'banner-warn' : 'banner-ok';
  }

  protected indicatorTitle(d: Dashboard): string {
    return d.indicator === 'Attention' ? 'Atenção' : d.indicator === 'Review' ? 'Revisar' : 'Sem alertas em aberto';
  }

  protected load(): void {
    this.state.set('loading');
    this.api.dashboard().subscribe({
      next: d => { this.data.set(d); this.state.set('ready'); },
      error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
    });
  }
}
