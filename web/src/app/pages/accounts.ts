import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { ACCOUNT_TYPE_LABEL } from '../core/labels';
import { Account, AccountType } from '../core/models';

@Component({
  selector: 'app-accounts',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="page-head"><h1>Contas e cartões</h1></div>

    @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

    <section class="card">
      <h2>Nova conta ou cartão</h2>
      <form [formGroup]="form" (ngSubmit)="create()" class="grid-form" novalidate>
        <div><label for="n">Apelido</label><input id="n" formControlName="name" placeholder="Ex.: Cartão principal" /></div>
        <div><label for="i">Instituição</label><input id="i" formControlName="institutionName" placeholder="Ex.: Banco X" /></div>
        <div><label for="l">Últimos 4 dígitos (opcional)</label>
          <input id="l" formControlName="last4" inputmode="numeric" maxlength="4" placeholder="1234" /></div>
        <div><label for="t">Tipo</label>
          <select id="t" formControlName="type">
            @for (t of types; track t.value) { <option [value]="t.value">{{ t.label }}</option> }
          </select></div>
        <div class="end"><button type="submit" class="btn primary" [disabled]="busy()">Cadastrar</button></div>
      </form>
      <p class="muted small">Guardamos apenas os 4 últimos dígitos. Nunca informe o número completo, CVV ou senhas.</p>
    </section>

    <section class="card">
      <h2>Suas contas</h2>
      @if (accounts().length === 0) { <p class="muted">Nenhuma conta cadastrada ainda.</p> }
      <ul class="list">
        @for (a of accounts(); track a.id) {
          <li class="row">
            <span class="grow">
              <a [routerLink]="['/accounts', a.id]"><strong>{{ a.name }}</strong></a><br>
              <span class="muted small">{{ a.institutionName }} · {{ typeLabel[a.type] }}{{ a.last4 ? ' · final ' + a.last4 : '' }}</span>
            </span>
            <span class="muted small">{{ a.transactionCount }} transações</span>
            <a class="btn" [routerLink]="['/accounts', a.id]">Abrir</a>
            <button type="button" class="btn danger" (click)="remove(a)">Excluir</button>
          </li>
        }
      </ul>
    </section>
  `,
})
export class AccountsPage {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);

  protected readonly typeLabel = ACCOUNT_TYPE_LABEL;
  protected readonly types = (Object.keys(ACCOUNT_TYPE_LABEL) as AccountType[])
    .map(value => ({ value, label: ACCOUNT_TYPE_LABEL[value] }));

  protected readonly accounts = signal<Account[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(80)]],
    institutionName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(80)]],
    last4: ['', [Validators.pattern(/^\d{4}$/)]],
    type: ['CreditCard' as AccountType],
  });

  constructor() { this.load(); }

  protected create(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.error.set('Preencha apelido e instituição; os últimos dígitos, se informados, devem ter 4 números.');
      return;
    }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.api.createAccount({ ...v, last4: v.last4 || null }).subscribe({
      next: () => { this.busy.set(false); this.form.reset({ type: 'CreditCard' }); this.load(); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }

  protected remove(account: Account): void {
    if (!confirm(`Excluir "${account.name}" e todas as suas transações e alertas?`)) return;
    this.api.deleteAccount(account.id).subscribe({
      next: () => this.load(),
      error: (err: unknown) => this.error.set(errorMessage(err)),
    });
  }

  private load(): void {
    this.api.accounts().subscribe({
      next: a => this.accounts.set(a),
      error: (err: unknown) => this.error.set(errorMessage(err)),
    });
  }
}
