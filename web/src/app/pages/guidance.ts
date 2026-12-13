import { Component, inject, signal } from '@angular/core';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { Guidance } from '../core/models';

@Component({
  selector: 'app-guidance',
  template: `
    <div class="page-head"><h1>Orientações de segurança</h1></div>
    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }
    @if (data(); as g) {
      <section class="card">
        <h2>{{ g.title }}</h2>
        <ol class="steps">
          @for (s of g.steps; track s.title) {
            <li><strong>{{ s.title }}</strong><br><span class="muted">{{ s.description }}</span></li>
          }
        </ol>
        <p class="alert-box info">{{ g.notice }}</p>
      </section>
    } @else { <p class="muted">Carregando…</p> }
  `,
})
export class GuidancePage {
  protected readonly data = signal<Guidance | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    inject(ApiService).guidance().subscribe({
      next: g => this.data.set(g),
      error: (err: unknown) => this.error.set(errorMessage(err)),
    });
  }
}
