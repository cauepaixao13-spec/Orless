import { HttpErrorResponse } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { ACCOUNT_TYPE_LABEL } from '../core/labels';
import { Account, AnalysisSummary, ImportResult, Paged, Transaction } from '../core/models';

@Component({
  selector: 'app-account-detail',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <p><a routerLink="/accounts">← Contas</a></p>
    @if (account(); as a) {
      <div class="page-head">
        <div>
          <h1>{{ a.name }}</h1>
          <p class="muted">{{ a.institutionName }} · {{ typeLabel[a.type] }}{{ a.last4 ? ' · final ' + a.last4 : '' }}</p>
        </div>
      </div>
    }

    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

    <section class="card">
      <h2>1. Importar extrato (CSV)</h2>
      <p class="muted small">Colunas: <code>data;descricao;valor</code>. Valor negativo = saída. Máx. 5 MB e 5.000 linhas.</p>
      <div class="row wrap">
        <input type="file" accept=".csv,text/csv" (change)="onFile($event)" aria-label="Arquivo CSV" />
        <button type="button" class="btn primary" [disabled]="!file() || busy()" (click)="upload()">Importar</button>
      </div>
      @if (importResult(); as r) {
        <div [class]="r.imported + r.duplicates > 0 ? 'alert-box ok' : 'alert-box error'" role="status">
          <strong>{{ r.imported }}</strong> importadas · <strong>{{ r.duplicates }}</strong> já existiam ·
          <strong>{{ r.rejected }}</strong> rejeitadas
          @if (r.errors.length) {
            <ul>@for (e of r.errors; track $index) { <li>Linha {{ e.line }}: {{ e.message }}</li> }</ul>
          }
        </div>
      }
    </section>

    <section class="card">
      <h2>2. Analisar</h2>
      <p class="muted small">Aplica as regras de risco e gera alertas explicáveis. Pode ser executado de novo a qualquer momento.</p>
      <button type="button" class="btn primary" [disabled]="busy()" (click)="analyze()">Executar análise</button>
      @if (summary(); as s) {
        <div class="alert-box ok" role="status">
          {{ s.transactionsAnalyzed }} transações analisadas · {{ s.alertsCreated }} novos alertas ·
          {{ s.alertsUpdated }} atualizados · {{ s.alertsRemoved }} removidos ·
          <strong>{{ s.openAlerts }} em aberto</strong>.
          <a [routerLink]="['/alerts']" [queryParams]="{ accountId: id() }">Ver alertas</a>
        </div>
      }
    </section>

    <section class="card">
      <h2>Transações</h2>
      @if (txs(); as p) {
        @if (p.items.length === 0) { <p class="muted">Nenhuma transação. Importe um CSV acima.</p> }
        @else {
          <div class="table-wrap">
            <table>
              <thead><tr><th>Data (UTC)</th><th>Descrição</th><th class="num">Valor</th></tr></thead>
              <tbody>
                @for (t of p.items; track t.id) {
                  <tr><td>{{ t.occurredAt | date:'dd/MM/yyyy HH:mm':'UTC' }}</td><td>{{ t.description }}</td>
                    <td class="num" [class.neg]="t.amount < 0">{{ t.amount | currency:'BRL' }}</td></tr>
                }
              </tbody>
            </table>
          </div>
          <div class="pager">
            <button type="button" class="btn" [disabled]="page() <= 1" (click)="go(page() - 1)">Anterior</button>
            <span class="muted">Página {{ p.page }} de {{ pages(p) }} · {{ p.total }} no total</span>
            <button type="button" class="btn" [disabled]="page() >= pages(p)" (click)="go(page() + 1)">Próxima</button>
          </div>
        }
      }
    </section>
  `,
})
export class AccountDetailPage {
  private readonly api = inject(ApiService);

  readonly id = input.required<string>();

  protected readonly typeLabel = ACCOUNT_TYPE_LABEL;
  protected readonly account = signal<Account | null>(null);
  protected readonly txs = signal<Paged<Transaction> | null>(null);
  protected readonly page = signal(1);
  protected readonly file = signal<File | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly importResult = signal<ImportResult | null>(null);
  protected readonly summary = signal<AnalysisSummary | null>(null);

  constructor() {
    effect(() => {
      const id = this.id();
      this.page.set(1);
      this.api.account(id).subscribe({
        next: a => this.account.set(a),
        error: (err: unknown) => this.error.set(errorMessage(err)),
      });
    });
    effect(() => this.loadTransactions(this.id(), this.page()));
  }

  protected pages(p: Paged<Transaction>): number { return Math.max(1, Math.ceil(p.total / p.pageSize)); }
  protected go(page: number): void { this.page.set(page); }

  protected onFile(event: Event): void {
    this.file.set((event.target as HTMLInputElement).files?.[0] ?? null);
  }

  protected upload(): void {
    const file = this.file();
    if (!file) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.importCsv(this.id(), file).subscribe({
      next: r => { this.busy.set(false); this.importResult.set(r); this.refresh(); },
      error: (err: unknown) => {
        this.busy.set(false);
        if (err instanceof HttpErrorResponse && err.status === 422 && err.error?.errors) {
          this.importResult.set(err.error as ImportResult); // nenhuma linha válida: mostra o relatório
        } else {
          this.error.set(errorMessage(err));
        }
      },
    });
  }

  protected analyze(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.analyze(this.id()).subscribe({
      next: s => { this.busy.set(false); this.summary.set(s); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }

  private refresh(): void {
    this.page.set(1);
    this.loadTransactions(this.id(), 1);
    this.api.account(this.id()).subscribe({ next: a => this.account.set(a) });
  }

  private loadTransactions(id: string, page: number): void {
    this.api.transactions(id, page).subscribe({
      next: p => this.txs.set(p),
      error: (err: unknown) => this.error.set(errorMessage(err)),
    });
  }
}
