import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage, isOffline } from '../core/errors';
import { CLASS_HINT, CLASS_LABEL, RULE_LABEL, STATUS_LABEL } from '../core/labels';
import { Alert, AlertStatus, Guidance } from '../core/models';
import { Icon } from '../shared/icon';
import { Modal } from '../shared/modal';
import { ScoreGauge } from '../shared/score-gauge';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-alert-detail',
  imports: [CurrencyPipe, DatePipe, RouterLink, Icon, Modal, ScoreGauge, StateBlock],
  template: `
    <a routerLink="/alerts" class="back"><app-icon name="arrow" [size]="16" /> Voltar para alertas</a>

    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando análise…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" actionLabel="Tentar novamente" (action)="reload()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar este alerta" text="Ele pode ter sido removido pela política de retenção." actionLabel="Tentar novamente" (action)="reload()" /> }
      @case ('ready') {
        @if (alert(); as a) {
          @if (error()) { <div class="banner banner-danger" role="alert"><app-icon name="warning" [size]="18" /><span>{{ error() }}</span></div> }

          <header class="detail-head card">
            <app-score-gauge [score]="a.score" [level]="a.level" [size]="124" />
            <div class="grow">
              <div class="chips">
                <span [class]="'chip ' + (a.classification === 'Suspicion' ? 'chip-red' : 'chip-amber')">{{ cls[a.classification] }}</span>
                <span class="chip chip-gray">{{ st[a.status] }}</span>
                @if (a.isDemo) { <span class="chip chip-blue">Dados simulados</span> }
              </div>
              <h1>{{ a.title }}</h1>
              <p class="muted">{{ hint[a.classification] }}</p>
              <p class="note"><app-icon name="info" [size]="16" /> {{ a.notice }}</p>
            </div>
          </header>

          <section class="card">
            <h2>Por que este alerta foi gerado</h2>
            <p class="lead">{{ a.explanation }}</p>
          </section>

          <section class="card">
            <div class="card-head"><h2>Como a pontuação foi calculada</h2><span class="muted small">cada fator soma (ou subtrai) pontos; o total é limitado a 100</span></div>
            <ul class="factors">
              @for (r of a.reasons; track r.ruleCode) {
                <li class="factor">
                  <div class="factor-top">
                    <strong>{{ rule(r.ruleCode) }}</strong>
                    <span [class]="'factor-points ' + (r.points < 0 ? 'neg' : 'pos')">{{ r.points > 0 ? '+' : '' }}{{ r.points }}</span>
                  </div>
                  <div class="factor-track"><div [class]="'factor-fill ' + (r.points < 0 ? 'neg' : 'pos')" [style.width.%]="width(r.points)"></div></div>
                  <p class="small muted">{{ r.message }}</p>
                </li>
              }
            </ul>
            <div class="factor-total"><span>Soma dos fatores: {{ sum() }}</span><strong>Pontuação final: {{ a.score }} / 100</strong></div>
            <p class="hint">Alerta é gerado a partir de 40 pontos; suspeita, a partir de 70. As regras são determinísticas e auditáveis, e o resultado é sempre um indício.</p>
          </section>

          <section class="card">
            <h2>Movimentação sinalizada</h2>
            <dl class="meta">
              <div><dt>Data e hora (UTC)</dt><dd>{{ a.occurredAt | date: 'dd/MM/yyyy HH:mm' : 'UTC' }}</dd></div>
              <div><dt>Descrição</dt><dd>{{ a.merchantLabel }}</dd></div>
              <div><dt>Valor</dt><dd>{{ a.amount | currency: 'BRL' }}</dd></div>
              <div><dt>Conta</dt><dd>{{ a.accountName }}</dd></div>
            </dl>
            <p class="hint">Só estes metadados mínimos ficam guardados, e por tempo limitado. O extrato original não é armazenado.</p>
          </section>

          <section class="card">
            <h2>O que você quer fazer?</h2>
            <div class="actions-row wrap">
              @if (a.status !== 'Recognized') { <button type="button" class="btn btn-ghost" [disabled]="busy()" (click)="set('Recognized')"><app-icon name="check" [size]="16" /> Reconheço esta movimentação</button> }
              @if (a.status !== 'Disputed') { <button type="button" class="btn btn-ghost" [disabled]="busy()" (click)="set('Disputed')"><app-icon name="shield" [size]="16" /> Não reconheço / contestei</button> }
              @if (a.status !== 'ConfirmedFraud') { <button type="button" class="btn btn-danger-ghost" [disabled]="busy()" (click)="confirmFraud.set(true)"><app-icon name="warning" [size]="16" /> O banco confirmou a fraude</button> }
              @if (a.status !== 'Open') { <button type="button" class="btn btn-ghost" [disabled]="busy()" (click)="set('Open')">Reabrir</button> }
            </div>
            <p class="hint">Ao reconhecer, o ORLESS passa a reduzir o risco de movimentações futuras deste estabelecimento nesta conta (e explica isso quando acontece).</p>
          </section>

          @if (guidance(); as g) {
            <section class="card">
              <h2>{{ g.title }}</h2>
              <ol class="steps">
                @for (s of g.steps; track s.title) { <li><strong>{{ s.title }}</strong><span class="muted">{{ s.description }}</span></li> }
              </ol>
              <p class="hint">{{ g.notice }}</p>
            </section>
          }
        }
      }
    }

    <app-modal [open]="confirmFraud()" title="Informar fraude confirmada" (closed)="confirmFraud.set(false)">
      <p>Use esta opção apenas se o <strong>banco ou o emissor do cartão já confirmou</strong> que a movimentação foi fraude. O ORLESS nunca faz essa classificação sozinho.</p>
      <div class="actions-row end">
        <button type="button" class="btn btn-ghost" (click)="confirmFraud.set(false)">Cancelar</button>
        <button type="button" class="btn btn-danger" (click)="set('ConfirmedFraud'); confirmFraud.set(false)">Confirmar</button>
      </div>
    </app-modal>
  `,
})
export class AlertDetailPage {
  private readonly api = inject(ApiService);

  readonly id = input.required<string>();

  protected readonly cls = CLASS_LABEL;
  protected readonly hint = CLASS_HINT;
  protected readonly st = STATUS_LABEL;
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly alert = signal<Alert | null>(null);
  protected readonly guidance = signal<Guidance | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly confirmFraud = signal(false);
  private readonly tick = signal(0);

  protected readonly sum = computed(() => (this.alert()?.reasons ?? []).reduce((n, r) => n + r.points, 0));
  private readonly maxPoints = computed(() => Math.max(1, ...(this.alert()?.reasons ?? []).map(r => Math.abs(r.points))));

  constructor() {
    effect(() => {
      const id = this.id();
      this.tick();
      this.state.set('loading');
      this.api.alert(id).subscribe({
        next: a => { this.alert.set(a); this.state.set('ready'); },
        error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
      });
      this.api.alertGuidance(id).subscribe({ next: g => this.guidance.set(g), error: () => this.guidance.set(null) });
    });
  }

  protected rule(code: string): string { return RULE_LABEL[code] ?? code; }
  protected width(points: number): number { return Math.max(6, (Math.abs(points) / this.maxPoints()) * 100); }
  protected reload(): void { this.tick.update(n => n + 1); }

  protected set(status: AlertStatus): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.setAlertStatus(this.id(), status).subscribe({
      next: a => { this.alert.set(a); this.busy.set(false); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }
}
