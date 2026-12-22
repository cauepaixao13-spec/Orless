import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage, isOffline } from '../core/errors';
import { ACCOUNT_TYPE_LABEL } from '../core/labels';
import { Account, AccountType, ImportOutcome } from '../core/models';
import { Icon } from '../shared/icon';
import { Modal } from '../shared/modal';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-import',
  imports: [ReactiveFormsModule, RouterLink, Icon, Modal, StateBlock],
  template: `
    <header class="page-head">
      <div><h1>Importar extrato</h1><p class="page-sub">Análise pontual de um arquivo CSV ou OFX. Complementa a conexão financeira, útil para histórico e demonstração.</p></div>
    </header>

    <div class="banner banner-info"><app-icon name="lock" [size]="18" />
      <span><strong>O arquivo não é guardado.</strong> Ele é lido em memória e descartado. Ficam apenas os alertas (metadados mínimos) e, se você permitir, indicadores agregados do seu perfil de gastos.</span></div>

    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando contas…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar suas contas" actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('ready') {
        <section class="card">
          <h2>1. Escolha a conta</h2>
          @if (accounts().length) {
            <div class="field">
              <label for="acc">Conta ou cartão</label>
              <select id="acc" class="select" (change)="accountId.set($any($event.target).value)">
                @for (a of accounts(); track a.id) { <option [value]="a.id" [selected]="a.id === accountId()">{{ a.name }} · {{ a.institutionName }}{{ a.last4 ? ' · final ' + a.last4 : '' }}{{ a.isDemo ? ' (simulada)' : '' }}</option> }
              </select>
            </div>
            @if (selected(); as s) {
              @if (s.profile) { <p class="hint">Perfil atual: {{ s.profile.monitoredDebits }} saídas incorporadas ao perfil agregado.</p> }
              <button type="button" class="link-sm" (click)="removeTarget.set(s)">Remover esta conta</button>
            }
          } @else {
            <p class="muted">Você ainda não tem conta cadastrada. Crie uma abaixo para importar o arquivo.</p>
          }

          @if (accountError()) { <div class="banner banner-danger" role="alert"><app-icon name="warning" [size]="18" /><span>{{ accountError() }}</span></div> }

          <button type="button" class="link-sm" (click)="newOpen.set(!newOpen()); accountError.set(null)">{{ newOpen() ? 'Cancelar' : '+ Cadastrar nova conta/cartão' }}</button>
          @if (newOpen()) {
            <form [formGroup]="newForm" (ngSubmit)="createAccount()" class="inline-form" novalidate>
              <div class="field"><label for="n">Apelido</label><input id="n" class="input" formControlName="name" placeholder="Ex.: Cartão principal" /></div>
              <div class="field"><label for="i">Instituição</label><input id="i" class="input" formControlName="institutionName" placeholder="Ex.: Banco X" /></div>
              <div class="field"><label for="l">Últimos 4 dígitos (opcional)</label><input id="l" class="input" formControlName="last4" inputmode="numeric" maxlength="4" placeholder="1234" /></div>
              <div class="field"><label for="t">Tipo</label>
                <select id="t" class="select" formControlName="type">@for (t of types; track t.value) { <option [value]="t.value">{{ t.label }}</option> }</select></div>
              <div class="field end"><button type="submit" class="btn btn-primary" [disabled]="creating()">Cadastrar</button></div>
            </form>
            <p class="hint">Guardamos só o apelido, a instituição e os 4 últimos dígitos. Nunca informe o número completo, CVV ou senhas.</p>
          }
        </section>

        <section class="card">
          <h2>2. Envie o arquivo</h2>
          <label class="dropzone" [class.has-file]="!!file()">
            <input type="file" accept=".csv,.ofx,text/csv" (change)="onFile($event)" />
            <app-icon name="upload" [size]="28" />
            @if (file(); as f) { <strong>{{ f.name }}</strong><span class="muted small">{{ sizeText(f.size) }} · clique para trocar</span> }
            @else { <strong>Clique para escolher um arquivo</strong><span class="muted small">CSV (data;descricao;valor) ou OFX · até 5 MB</span> }
          </label>

          <label class="checkbox">
            <input type="checkbox" [checked]="learn()" (change)="learn.set($any($event.target).checked)" />
            Usar este arquivo para calibrar meu perfil (guarda apenas indicadores agregados; transações já contadas não são contadas de novo)
          </label>

          @if (error()) { <div class="banner banner-danger" role="alert"><app-icon name="warning" [size]="18" /><span>{{ error() }}</span></div> }

          <div class="actions-row">
            <button type="button" class="btn btn-primary" [disabled]="!file() || !accountId() || busy()" (click)="submit()">
              @if (busy()) { <span class="spinner spinner-sm"></span> Analisando… } @else { <app-icon name="activity" [size]="16" /> Analisar arquivo }
            </button>
          </div>
        </section>

        @if (result(); as r) {
          <section class="card result">
            <div class="card-head"><h2>Resultado da análise</h2><span class="chip chip-green"><app-icon name="check" [size]="13" /> Arquivo descartado</span></div>
            <div class="grid-4 compact">
              <div class="stat"><span class="stat-label">Linhas lidas</span><span class="stat-value">{{ r.rowsRead }}</span></div>
              <div class="stat"><span class="stat-label">Alertas novos</span><span class="stat-value">{{ r.alertsCreated }}</span></div>
              <div class="stat"><span class="stat-label">Já conhecidos</span><span class="stat-value">{{ r.alertsAlreadyKnown }}</span></div>
              <div class="stat"><span class="stat-label">Rejeitadas</span><span class="stat-value">{{ r.rejected }}</span></div>
            </div>
            <p class="muted">{{ r.message }} @if (r.profileUpdated) { Perfil agregado atualizado com {{ r.debitsMergedIntoProfile }} saída(s). } @else { O perfil não foi alterado. }</p>
            @if (r.errors.length) {
              <details class="errors"><summary>{{ r.errors.length }} linha(s) com problema</summary>
                <ul>@for (e of r.errors; track $index) { <li>Linha {{ e.line }}: {{ e.message }}</li> }</ul></details>
            }
            <a class="btn btn-primary" routerLink="/alerts"><app-icon name="bell" [size]="16" /> Ver alertas</a>
          </section>
        }
      }
    }

    <app-modal [open]="!!removeTarget()" title="Remover conta" (closed)="removeTarget.set(null)">
      @if (removeTarget(); as t) {
        <p>Remover <strong>{{ t.name }} · {{ t.institutionName }}</strong>? O perfil agregado e os alertas desta conta também são apagados. <strong>Não pode ser desfeito.</strong></p>
        @if (t.connectionId) { <p class="small muted">Esta conta veio de uma conexão e deixará de ser monitorada nela.</p> }
        <div class="actions-row end">
          <button type="button" class="btn btn-ghost" (click)="removeTarget.set(null)">Cancelar</button>
          <button type="button" class="btn btn-danger" [disabled]="removing()" (click)="removeAccount()">Remover</button>
        </div>
      }
    </app-modal>
  `,
})
export class ImportPage {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);

  protected readonly types = (Object.keys(ACCOUNT_TYPE_LABEL) as AccountType[]).map(value => ({ value, label: ACCOUNT_TYPE_LABEL[value] }));
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly accounts = signal<Account[]>([]);
  protected readonly accountId = signal('');
  protected readonly selected = computed(() => this.accounts().find(a => a.id === this.accountId()) ?? null);
  protected readonly file = signal<File | null>(null);
  protected readonly learn = signal(true);
  protected readonly busy = signal(false);
  protected readonly creating = signal(false);
  protected readonly newOpen = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly accountError = signal<string | null>(null);
  protected readonly removeTarget = signal<Account | null>(null);
  protected readonly removing = signal(false);
  protected readonly result = signal<ImportOutcome | null>(null);

  protected readonly newForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
    institutionName: ['', [Validators.required, Validators.minLength(2)]],
    last4: ['', [Validators.pattern(/^\d{4}$/)]],
    type: ['CreditCard' as AccountType],
  });

  constructor() { this.load(); }

  protected load(): void {
    this.state.set('loading');
    this.api.accounts().subscribe({
      next: a => {
        this.accounts.set(a);
        if (!this.accountId() && a.length) this.accountId.set(a[0].id);
        this.state.set('ready');
      },
      error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
    });
  }

  protected sizeText(bytes: number): string { return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`; }

  protected onFile(e: Event): void {
    const input = e.target as HTMLInputElement;
    this.file.set(input.files?.[0] ?? null);
    input.value = ''; // permite escolher o mesmo arquivo de novo
    this.result.set(null);
    this.error.set(null);
  }

  protected createAccount(): void {
    if (this.creating()) return;
    this.newForm.markAllAsTouched();
    if (this.newForm.invalid) { this.accountError.set('Preencha apelido e instituição; os últimos dígitos, se informados, devem ter 4 números.'); return; }
    const v = this.newForm.getRawValue();
    this.creating.set(true);
    this.accountError.set(null);
    this.api.createAccount({ ...v, last4: v.last4 || null }).subscribe({
      next: a => {
        this.creating.set(false);
        this.newOpen.set(false);
        this.newForm.reset({ type: 'CreditCard' });
        this.accountId.set(a.id);
        this.load();
      },
      error: (err: unknown) => { this.creating.set(false); this.accountError.set(errorMessage(err)); },
    });
  }

  protected removeAccount(): void {
    const target = this.removeTarget();
    if (!target) return;
    this.removing.set(true);
    this.accountError.set(null);
    this.api.deleteAccount(target.id).subscribe({
      next: () => { this.removing.set(false); this.removeTarget.set(null); this.accountId.set(''); this.result.set(null); this.load(); },
      error: (err: unknown) => { this.removing.set(false); this.removeTarget.set(null); this.accountError.set(errorMessage(err)); },
    });
  }

  protected submit(): void {
    const file = this.file();
    if (!file || !this.accountId()) return;
    this.busy.set(true);
    this.error.set(null);
    this.result.set(null);
    this.api.importFile(this.accountId(), file, this.learn()).subscribe({
      next: r => { this.busy.set(false); this.result.set(r); this.file.set(null); this.load(); },
      error: (err: unknown) => {
        this.busy.set(false);
        const body = (err as { error?: ImportOutcome }).error;
        if (body && typeof body.rowsRead === 'number') this.result.set(body);
        else this.error.set(errorMessage(err));
      },
    });
  }
}
