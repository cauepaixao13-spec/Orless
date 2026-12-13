import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { LEVEL_LABEL, STATUS_LABEL } from '../core/labels';
import { Alert, AlertStatus, Guidance } from '../core/models';

@Component({
  selector: 'app-alert-detail',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <p><a routerLink="/alerts">← Alertas</a></p>
    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

    @if (alert(); as a) {
      <section class="card">
        <div class="row wrap">
          <span [class]="'badge ' + a.level.toLowerCase()">{{ levelLabel[a.level] }} · pontuação {{ a.score }}</span>
          <span class="status">{{ statusLabel[a.status] }}</span>
        </div>
        <h1>{{ a.title }}</h1>
        <p>
          <strong>{{ a.description }}</strong> · <span class="amount">{{ a.amount | currency:'BRL' }}</span><br>
          <span class="muted">{{ a.occurredAt | date:'dd/MM/yyyy HH:mm':'UTC' }} (UTC) · {{ a.accountName }}
            @if (a.relatedCount > 1) { · primeira de {{ a.relatedCount }} transações da sequência }</span>
        </p>

        <h2>Por que este alerta foi gerado</h2>
        <ul class="list">
          @for (r of a.reasons; track r.ruleCode) {
            <li class="row"><span class="badge neutral">+{{ r.points }}</span><span class="grow">{{ r.message }}</span></li>
          }
        </ul>
        <p class="alert-box info">{{ a.notice }}</p>

        <h2>O que você quer fazer?</h2>
        <div class="row wrap">
          <button type="button" class="btn" [disabled]="busy()" (click)="setStatus('Recognized')">Reconheço esta movimentação</button>
          <button type="button" class="btn danger" [disabled]="busy()" (click)="setStatus('Disputed')">Não reconheço / contestei</button>
          @if (a.status !== 'Open') {
            <button type="button" class="btn ghost" [disabled]="busy()" (click)="setStatus('Open')">Reabrir</button>
          }
        </div>
      </section>
    }

    @if (guidance(); as g) {
      <section class="card">
        <h2>{{ g.title }}</h2>
        <ol class="steps">
          @for (s of g.steps; track s.title) {
            <li><strong>{{ s.title }}</strong><br><span class="muted">{{ s.description }}</span></li>
          }
        </ol>
        <p class="alert-box info">{{ g.notice }}</p>
      </section>
    }
  `,
})
export class AlertDetailPage {
  private readonly api = inject(ApiService);

  readonly id = input.required<string>();

  protected readonly levelLabel = LEVEL_LABEL;
  protected readonly statusLabel = STATUS_LABEL;
  protected readonly alert = signal<Alert | null>(null);
  protected readonly guidance = signal<Guidance | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      const id = this.id();
      this.api.alert(id).subscribe({
        next: a => this.alert.set(a),
        error: (err: unknown) => this.error.set(errorMessage(err)),
      });
      this.api.alertGuidance(id).subscribe({
        next: g => this.guidance.set(g),
        error: (err: unknown) => this.error.set(errorMessage(err)),
      });
    });
  }

  protected setStatus(status: AlertStatus): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.setAlertStatus(this.id(), status).subscribe({
      next: a => { this.alert.set(a); this.busy.set(false); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }
}
