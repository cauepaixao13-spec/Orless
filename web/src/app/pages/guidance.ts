import { Component, inject, signal } from '@angular/core';
import { ApiService } from '../core/api.service';
import { isOffline } from '../core/errors';
import { Guidance } from '../core/models';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-guidance',
  imports: [StateBlock],
  template: `
    <header class="page-head"><div><h1>Orientações de segurança</h1><p class="page-sub">O que fazer diante de uma movimentação que você não reconhece.</p></div></header>
    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando orientações…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar" actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('ready') {
        @if (data(); as g) {
          <section class="card">
            <h2>{{ g.title }}</h2>
            <ol class="steps">@for (s of g.steps; track s.title) { <li><strong>{{ s.title }}</strong><span class="muted">{{ s.description }}</span></li> }</ol>
            <p class="hint">{{ g.notice }}</p>
          </section>
        }
      }
    }
  `,
})
export class GuidancePage {
  private readonly api = inject(ApiService);
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly data = signal<Guidance | null>(null);

  constructor() { this.load(); }

  protected load(): void {
    this.state.set('loading');
    this.api.guidance().subscribe({
      next: g => { this.data.set(g); this.state.set('ready'); },
      error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
    });
  }
}
