import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { errorMessage } from '../core/errors';
import { validityText } from '../core/format';
import { CONNECTION_STATUS, EVENT_LABEL, PERMISSION_LABEL } from '../core/labels';
import { Connection, ConsentEvent, PrivacyPolicy } from '../core/models';
import { Icon } from '../shared/icon';
import { Modal } from '../shared/modal';
import { StateBlock } from '../shared/state-block';

type Tab = 'privacy' | 'consents' | 'security';

@Component({
  selector: 'app-settings',
  imports: [DatePipe, ReactiveFormsModule, RouterLink, Icon, Modal, StateBlock],
  template: `
    <header class="page-head"><div><h1>Configurações</h1><p class="page-sub">Privacidade, consentimentos e segurança da sua conta.</p></div></header>

    <div class="tabs" role="tablist">
      <button type="button" role="tab" class="tab" [class.active]="tab() === 'privacy'" (click)="tab.set('privacy')">Privacidade</button>
      <button type="button" role="tab" class="tab" [class.active]="tab() === 'consents'" (click)="openConsents()">Consentimentos</button>
      <button type="button" role="tab" class="tab" [class.active]="tab() === 'security'" (click)="tab.set('security')">Segurança</button>
    </div>

    @if (notice(); as n) { <div [class]="'banner ' + (n.ok ? 'banner-ok' : 'banner-danger')" role="status"><app-icon [name]="n.ok ? 'check' : 'warning'" [size]="18" /><span>{{ n.text }}</span></div> }

    @switch (tab()) {
      @case ('privacy') {
        @if (policy(); as p) {
          <section class="grid-2">
            <div class="card"><h2><app-icon name="check" [size]="18" /> O que armazenamos</h2><ul class="bullets">@for (s of p.stored; track $index) { <li>{{ s }}</li> }</ul></div>
            <div class="card"><h2><app-icon name="x" [size]="18" /> O que não armazenamos</h2><ul class="bullets">@for (s of p.notStored; track $index) { <li>{{ s }}</li> }</ul></div>
          </section>
          <section class="card">
            <h2>Retenção</h2>
            <dl class="meta">
              <div><dt>Alertas</dt><dd>{{ p.retention.alertDays }} dias</dd></div>
              <div><dt>Alertas contestados ou confirmados</dt><dd>{{ p.retention.disputedAlertDays }} dias</dd></div>
              <div><dt>Registros de segurança</dt><dd>{{ p.retention.auditLogDays }} dias</dd></div>
            </dl>
            <p class="small muted"><strong>Revogação:</strong> {{ p.revocation }}</p>
            <p class="small muted">{{ p.notes }}</p>
          </section>
        } @else if (policyFailed()) { <app-state kind="error" title="Não foi possível carregar a política" actionLabel="Tentar novamente" (action)="loadPolicy()" /> }
        @else { <app-state kind="loading" title="Carregando política…" /> }

        <section class="card">
          <h2>Seus dados</h2>
          <div class="action-rows">
            <div><strong>Exportar meus dados</strong><span class="muted small">Baixe um arquivo JSON com o que o ORLESS guarda sobre você (não há extrato para exportar).</span></div>
            <button type="button" class="btn btn-ghost" [disabled]="busy()" (click)="exportData()"><app-icon name="download" [size]="16" /> Exportar</button>
          </div>
          <div class="action-rows">
            <div><strong>Apagar alertas e perfis</strong><span class="muted small">Remove alertas, indicadores agregados e estabelecimentos reconhecidos. Mantém suas contas e conexões.</span></div>
            <button type="button" class="btn btn-danger-ghost" [disabled]="busy()" (click)="confirmData.set(true)"><app-icon name="trash" [size]="16" /> Apagar</button>
          </div>
          <div class="action-rows">
            <div><strong>Excluir minha conta</strong><span class="muted small">Revoga todas as conexões e apaga tudo associado a você. Não pode ser desfeito.</span></div>
            <button type="button" class="btn btn-danger" (click)="deletePassword.set(''); confirmAccount.set(true)"><app-icon name="trash" [size]="16" /> Excluir conta</button>
          </div>
        </section>
      }
      @case ('consents') {
        <section class="card">
          <div class="card-head"><h2>Consentimentos concedidos</h2><a routerLink="/connections" class="link-sm">Gerenciar conexões</a></div>
          @if (connections().length === 0) { <app-state kind="empty" title="Nenhum consentimento" text="Você não concedeu acesso a nenhuma instituição." /> }
          <ul class="list">
            @for (c of connections(); track c.id) {
              <li class="list-item stack">
                <div class="row-top">
                  <div class="grow"><strong>{{ c.institutionName }}</strong>
                    <span class="muted small">{{ perms(c.permissions) }} · {{ c.status === 'Revoked' ? 'revogado' : validity(c.consentExpiresAt) }}</span></div>
                  <span [class]="'chip chip-' + status[c.status].tone">{{ status[c.status].label }}</span>
                  @if (c.isDemo) { <span class="chip chip-blue">Simulado</span> }
                </div>
                <ol class="timeline compact">
                  @for (e of events()[c.id] ?? []; track $index) { <li><strong>{{ eventLabel(e.type) }}</strong><span class="muted small">{{ e.createdAt | date: 'dd/MM/yyyy HH:mm' }}</span></li> }
                </ol>
              </li>
            }
          </ul>
          <p class="hint">Para revogar, use <a routerLink="/connections">Conexões</a>. Revogar interrompe novas coletas e apaga os perfis derivados.</p>
        </section>
      }
      @case ('security') {
        <section class="grid-2">
          <div class="card">
            <h2>Alterar senha</h2>
            <form [formGroup]="pwd" (ngSubmit)="changePassword()" novalidate>
              <div class="field"><label for="cp">Senha atual</label><input id="cp" class="input" type="password" formControlName="current" autocomplete="current-password" /></div>
              <div class="field"><label for="np">Nova senha</label><input id="np" class="input" type="password" formControlName="next" autocomplete="new-password" />
                <span class="hint">Mínimo de 8 caracteres.</span></div>
              <button type="submit" class="btn btn-primary" [disabled]="busy() || pwd.invalid">Salvar nova senha</button>
            </form>
          </div>
          <div class="card">
            <h2>Sessão</h2>
            <dl class="meta single">
              <div><dt>Conta</dt><dd>{{ auth.session()?.email }}</dd></div>
              <div><dt>Sessão válida até</dt><dd>{{ auth.session()?.expiresAt | date: 'dd/MM/yyyy HH:mm' }}</dd></div>
            </dl>
            <button type="button" class="btn btn-ghost" (click)="auth.logout()"><app-icon name="logout" [size]="16" /> Sair deste dispositivo</button>
            <div class="banner banner-info small"><app-icon name="info" [size]="16" /><span>Autenticação em dois fatores ainda não está disponível, e trocar a senha não encerra sessões já abertas (elas expiram no horário acima).</span></div>
          </div>
        </section>
      }
    }

    <app-modal [open]="confirmData()" title="Apagar alertas e perfis" (closed)="confirmData.set(false)">
      <p>Isso remove todos os seus alertas, indicadores agregados e estabelecimentos reconhecidos. Suas contas e conexões continuam existindo.</p>
      <div class="actions-row end"><button type="button" class="btn btn-ghost" (click)="confirmData.set(false)">Cancelar</button>
        <button type="button" class="btn btn-danger" [disabled]="busy()" (click)="deleteData()">Apagar</button></div>
    </app-modal>

    <app-modal [open]="confirmAccount()" title="Excluir minha conta" (closed)="confirmAccount.set(false)">
      <p>Esta ação revoga todas as conexões e apaga sua conta e tudo associado a ela. <strong>Não pode ser desfeita.</strong> Confirme com sua senha.</p>
      <div class="field"><label for="dp">Senha</label><input id="dp" class="input" type="password" autocomplete="current-password" (input)="deletePassword.set($any($event.target).value)" /></div>
      <div class="actions-row end"><button type="button" class="btn btn-ghost" (click)="confirmAccount.set(false)">Cancelar</button>
        <button type="button" class="btn btn-danger" [disabled]="busy() || !deletePassword()" (click)="deleteAccount()">Excluir definitivamente</button></div>
    </app-modal>
  `,
})
export class SettingsPage {
  protected readonly api = inject(ApiService);
  protected readonly auth = inject(AuthService);
  private readonly fb = inject(FormBuilder);

  protected readonly status = CONNECTION_STATUS;
  protected readonly tab = signal<Tab>('privacy');
  protected readonly policy = signal<PrivacyPolicy | null>(null);
  protected readonly connections = signal<Connection[]>([]);
  protected readonly events = signal<Record<string, ConsentEvent[]>>({});
  protected readonly busy = signal(false);
  protected readonly notice = signal<{ ok: boolean; text: string } | null>(null);
  protected readonly confirmData = signal(false);
  protected readonly confirmAccount = signal(false);
  protected readonly deletePassword = signal('');

  protected readonly pwd = this.fb.nonNullable.group({
    current: ['', Validators.required],
    next: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected readonly policyFailed = signal(false);

  constructor() { this.loadPolicy(); }

  protected loadPolicy(): void {
    this.policyFailed.set(false);
    this.api.privacyPolicy().subscribe({ next: p => this.policy.set(p), error: () => this.policyFailed.set(true) });
  }

  protected validity(iso: string | null): string { return validityText(iso); }
  protected eventLabel(t: string): string { return EVENT_LABEL[t] ?? t; }
  protected perms(csv: string): string { return csv ? csv.split(',').map(p => PERMISSION_LABEL[p] ?? p).join(', ') : 'sem permissões'; }

  protected openConsents(): void {
    this.tab.set('consents');
    this.api.connections().subscribe({
      next: list => {
        this.connections.set(list);
        for (const c of list) this.api.connectionEvents(c.id).subscribe({ next: e => this.events.update(m => ({ ...m, [c.id]: e })) });
      },
    });
  }

  protected exportData(): void {
    this.busy.set(true);
    this.api.exportData().subscribe({
      next: data => {
        const url = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }));
        const a = document.createElement('a');
        a.href = url;
        a.download = 'orless-meus-dados.json';
        a.click();
        URL.revokeObjectURL(url);
        this.busy.set(false);
        this.notice.set({ ok: true, text: 'Arquivo gerado. Ele contém apenas dados derivados e de cadastro.' });
      },
      error: (err: unknown) => { this.busy.set(false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected deleteData(): void {
    this.busy.set(true);
    this.api.deleteDerivedData().subscribe({
      next: () => { this.busy.set(false); this.confirmData.set(false); this.notice.set({ ok: true, text: 'Alertas, perfis agregados e estabelecimentos reconhecidos foram apagados.' }); },
      error: (err: unknown) => { this.busy.set(false); this.confirmData.set(false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected deleteAccount(): void {
    this.busy.set(true);
    this.api.deleteAccountWithPassword(this.deletePassword()).subscribe({
      next: () => { this.busy.set(false); this.auth.logout(); },
      error: (err: unknown) => { this.busy.set(false); this.confirmAccount.set(false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected changePassword(): void {
    if (this.pwd.invalid) return;
    const { current, next } = this.pwd.getRawValue();
    this.busy.set(true);
    this.api.changePassword(current, next).subscribe({
      next: () => { this.busy.set(false); this.pwd.reset(); this.notice.set({ ok: true, text: 'Senha alterada com sucesso.' }); },
      error: (err: unknown) => { this.busy.set(false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }
}
