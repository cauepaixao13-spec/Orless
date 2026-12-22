import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { ApiService } from '../core/api.service';
import { errorMessage, isOffline } from '../core/errors';
import { timeAgo, validityText } from '../core/format';
import { CONNECTION_STATUS, EVENT_LABEL, PERMISSION_LABEL } from '../core/labels';
import { Connection, ConsentEvent, InstitutionGroup } from '../core/models';
import { Icon } from '../shared/icon';
import { Modal } from '../shared/modal';
import { StateBlock } from '../shared/state-block';

@Component({
  selector: 'app-connections',
  imports: [DatePipe, Icon, Modal, StateBlock],
  template: `
    <header class="page-head">
      <div><h1>Conexões financeiras</h1><p class="page-sub">Instituições conectadas, estado do consentimento e permissões concedidas.</p></div>
      <button type="button" class="btn btn-primary" (click)="panel.set(!panel())"><app-icon name="link" [size]="16" /> {{ panel() ? 'Fechar' : 'Conectar instituição' }}</button>
    </header>

    @if (notice(); as n) {
      <div [class]="'banner ' + (n.ok ? 'banner-ok' : 'banner-danger')" role="status"><app-icon [name]="n.ok ? 'check' : 'warning'" [size]="18" /><span>{{ n.text }}</span></div>
    }

    @if (panel()) {
      <section class="card panel">
        <h2>Nova conexão</h2>
        @if (!hasRealProvider()) {
          <div class="banner banner-info"><app-icon name="info" [size]="18" />
            <span>Nenhum provedor real de Open Finance está configurado nesta instalação: isso depende de uma parceria com instituição habilitada. Só há o provedor de <strong>demonstração (dados simulados)</strong>.</span></div>
        }
        <div class="field">
          <label for="inst">Instituição</label>
          <select id="inst" class="select" [value]="selection()" (change)="selection.set($any($event.target).value)">
            <option value="">Selecione…</option>
            @for (g of groups(); track g.providerCode) {
              <optgroup [label]="g.providerName">
                @for (i of g.institutions; track i.code) { <option [value]="g.providerCode + '|' + i.code">{{ i.name }}</option> }
              </optgroup>
            }
          </select>
        </div>

        <div class="consent-box">
          <h3><app-icon name="lock" [size]="16" /> O que você autoriza</h3>
          <ul class="perm-list">
            <li><app-icon name="check" [size]="14" /> Consultar contas e cartões (somente leitura)</li>
            <li><app-icon name="check" [size]="14" /> Consultar transações para detectar movimentações fora do padrão</li>
          </ul>
          <p class="small muted">O ORLESS não movimenta dinheiro, não pede senha do banco e não guarda o extrato: guarda apenas indicadores agregados e os alertas. Você pode revogar quando quiser.</p>
          <label class="checkbox"><input type="checkbox" [checked]="consent()" (change)="consent.set($any($event.target).checked)" /> Li e autorizo o acesso descrito acima.</label>
        </div>

        <div class="actions-row">
          <button type="button" class="btn btn-primary" [disabled]="!selection() || !consent() || creating()" (click)="create()">
            @if (creating()) { <span class="spinner spinner-sm"></span> Conectando… } @else { Autorizar e conectar }
          </button>
        </div>
      </section>
    }

    @switch (state()) {
      @case ('loading') { <app-state kind="loading" title="Carregando conexões…" /> }
      @case ('offline') { <app-state kind="offline" title="Sem conexão" text="Verifique sua internet e tente de novo." actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('error') { <app-state kind="error" title="Não foi possível carregar as conexões" actionLabel="Tentar novamente" (action)="load()" /> }
      @case ('ready') {
        @if (connections().length === 0) {
          <app-state kind="empty" title="Nenhuma conexão ainda" text="Conecte uma instituição para monitorar suas movimentações continuamente. Você também pode usar a importação manual de extratos." actionLabel="Conectar instituição" (action)="panel.set(true)" />
        }
        <div class="conn-list">
          @for (c of connections(); track c.id) {
            <article class="card conn">
              <div class="conn-head">
                <span class="list-icon lg"><app-icon name="bank" [size]="22" /></span>
                <div class="grow">
                  <h3>{{ c.institutionName }}</h3>
                  <div class="chips">
                    <span [class]="'chip chip-' + status[c.status].tone">{{ status[c.status].label }}</span>
                    @if (c.isDemo) { <span class="chip chip-blue">Dados simulados</span> }
                  </div>
                </div>
                <div class="conn-actions">
                  @if (c.status === 'Active' || c.status === 'ProviderUnavailable' || c.status === 'Error') {
                    @if (c.consentExpiresAt) {
                      <button type="button" class="btn btn-ghost btn-sm" [disabled]="busy().has(c.id)" (click)="sync(c)">
                        @if (busy().has(c.id)) { <span class="spinner spinner-sm"></span> } @else { <app-icon name="refresh" [size]="15" /> } Sincronizar
                      </button>
                    }
                  }
                  @if (closed(c)) {
                    <button type="button" class="btn btn-danger-ghost btn-sm" (click)="deleteTarget.set(c)"><app-icon name="trash" [size]="15" /> Apagar</button>
                  } @else {
                    <button type="button" class="btn btn-danger-ghost btn-sm" (click)="askRevoke(c)"><app-icon name="x" [size]="15" /> Desconectar</button>
                  }
                </div>
              </div>

              @if (c.lastError && c.status !== 'Active') {
                <div class="banner banner-warn small"><app-icon name="warning" [size]="16" /><span>{{ c.lastError }}</span></div>
              }

              <dl class="meta">
                <div><dt>Última sincronização</dt><dd>{{ ago(c.lastSyncAt) }}</dd></div>
                <div><dt>Validade do consentimento</dt><dd>{{ c.status === 'Revoked' ? 'revogado' : validity(c.consentExpiresAt) }}</dd></div>
                <div><dt>Contas monitoradas</dt><dd>{{ c.accounts.length }}</dd></div>
                <div><dt>Criada em</dt><dd>{{ c.createdAt | date: 'dd/MM/yyyy' }}</dd></div>
              </dl>

              <div class="perms">
                <span class="muted small">Permissões concedidas</span>
                <div class="chips">
                  @for (p of perms(c.permissions); track p) { <span class="chip chip-gray">{{ p }}</span> }
                  @if (!c.permissions) { <span class="muted small">nenhuma</span> }
                </div>
              </div>

              <button type="button" class="link-sm" (click)="toggleEvents(c)">{{ openEvents() === c.id ? 'Ocultar' : 'Ver' }} histórico do consentimento</button>
              @if (openEvents() === c.id) {
                <ol class="timeline">
                  @for (e of events()[c.id] ?? []; track $index) {
                    <li><strong>{{ eventLabel(e.type) }}</strong><span class="muted small">{{ e.createdAt | date: 'dd/MM/yyyy HH:mm' }}@if (e.detail) { · {{ e.detail }} }</span></li>
                  } @empty { <li class="muted small">Sem eventos.</li> }
                </ol>
              }
            </article>
          }
        </div>
      }
    }

    <app-modal [open]="!!revokeTarget()" title="Desconectar instituição" (closed)="revokeTarget.set(null)">
      @if (revokeTarget(); as t) {
        <p>Ao desconectar <strong>{{ t.institutionName }}</strong>, o consentimento é revogado, o ORLESS deixa de consultar essa instituição e os perfis agregados são apagados.</p>
        <label class="checkbox"><input type="checkbox" [checked]="deleteData()" (change)="deleteData.set($any($event.target).checked)" /> Apagar também as contas e os alertas gerados por esta conexão</label>
        <p class="small muted">Se você mantiver os alertas, eles seguem a política de retenção e são apagados automaticamente depois do prazo.</p>
        <div class="actions-row end">
          <button type="button" class="btn btn-ghost" (click)="revokeTarget.set(null)">Cancelar</button>
          <button type="button" class="btn btn-danger" [disabled]="revoking()" (click)="confirmRevoke()">{{ revoking() ? 'Desconectando…' : 'Desconectar' }}</button>
        </div>
      }
    </app-modal>

    <app-modal [open]="!!deleteTarget()" title="Apagar conexão" (closed)="deleteTarget.set(null)">
      @if (deleteTarget(); as t) {
        <p>Apagar <strong>{{ t.institutionName }}</strong> da sua lista? As contas, os alertas e o histórico do consentimento desta conexão também são apagados. <strong>Não pode ser desfeito.</strong></p>
        <div class="actions-row end">
          <button type="button" class="btn btn-ghost" (click)="deleteTarget.set(null)">Cancelar</button>
          <button type="button" class="btn btn-danger" [disabled]="deleting()" (click)="confirmDelete()">{{ deleting() ? 'Apagando…' : 'Apagar' }}</button>
        </div>
      }
    </app-modal>
  `,
})
export class ConnectionsPage {
  private readonly api = inject(ApiService);

  protected readonly status = CONNECTION_STATUS;
  protected readonly state = signal<'loading' | 'ready' | 'error' | 'offline'>('loading');
  protected readonly connections = signal<Connection[]>([]);
  protected readonly groups = signal<InstitutionGroup[]>([]);
  protected readonly hasRealProvider = computed(() => this.groups().some(g => !g.isDemo));

  protected readonly panel = signal(false);
  protected readonly selection = signal('');
  protected readonly consent = signal(false);
  protected readonly creating = signal(false);
  protected readonly busy = signal<Set<string>>(new Set());
  protected readonly notice = signal<{ ok: boolean; text: string } | null>(null);

  protected readonly revokeTarget = signal<Connection | null>(null);
  protected readonly deleteData = signal(true);
  protected readonly revoking = signal(false);

  protected readonly deleteTarget = signal<Connection | null>(null);
  protected readonly deleting = signal(false);

  protected readonly openEvents = signal<string | null>(null);
  protected readonly events = signal<Record<string, ConsentEvent[]>>({});

  constructor() {
    this.load();
    this.api.institutions().subscribe({ next: g => this.groups.set(g), error: () => this.groups.set([]) });
  }

  protected ago(iso: string | null): string { return timeAgo(iso); }
  protected validity(iso: string | null): string { return validityText(iso); }
  protected eventLabel(t: string): string { return EVENT_LABEL[t] ?? t; }
  protected perms(csv: string): string[] { return csv ? csv.split(',').map(p => PERMISSION_LABEL[p] ?? p) : []; }

  protected load(): void {
    this.state.set('loading');
    this.api.connections().subscribe({
      next: c => { this.connections.set(c); this.state.set('ready'); },
      error: (err: unknown) => this.state.set(isOffline(err) ? 'offline' : 'error'),
    });
  }

  protected create(): void {
    const [providerCode, institutionCode] = this.selection().split('|');
    if (!providerCode || !institutionCode) return;
    this.creating.set(true);
    this.notice.set(null);
    this.api.createConnection(providerCode, institutionCode, []).subscribe({
      next: c => {
        this.creating.set(false);
        this.panel.set(false);
        this.selection.set('');
        this.consent.set(false);
        const ok = c.status === 'Active';
        this.notice.set({ ok, text: ok ? `Conectado a ${c.institutionName}. A primeira análise foi concluída.` : (c.lastError ?? 'Não foi possível conectar.') });
        this.load();
      },
      error: (err: unknown) => { this.creating.set(false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected sync(c: Connection): void {
    this.setBusy(c.id, true);
    this.notice.set(null);
    this.api.syncConnection(c.id).subscribe({
      next: r => {
        this.setBusy(c.id, false);
        const ok = r.status === 'Active';
        this.notice.set({ ok, text: ok ? `Sincronizado: ${r.transactionsAnalyzed} movimentações analisadas, ${r.alertsCreated} novo(s) alerta(s).` : r.message });
        this.load();
      },
      error: (err: unknown) => { this.setBusy(c.id, false); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected askRevoke(c: Connection): void { this.deleteData.set(true); this.revokeTarget.set(c); }

  protected confirmRevoke(): void {
    const c = this.revokeTarget();
    if (!c) return;
    this.revoking.set(true);
    this.api.revokeConnection(c.id, this.deleteData()).subscribe({
      next: () => {
        this.revoking.set(false);
        this.revokeTarget.set(null);
        this.notice.set({ ok: true, text: `Conexão com ${c.institutionName} revogada.` });
        this.load();
      },
      error: (err: unknown) => { this.revoking.set(false); this.revokeTarget.set(null); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  /** Conexão encerrada (ou que nunca chegou a conectar): pode ser apagada da lista. */
  protected closed(c: Connection): boolean { return c.status === 'Revoked' || c.status === 'Expired' || !c.consentExpiresAt; }

  protected confirmDelete(): void {
    const c = this.deleteTarget();
    if (!c) return;
    this.deleting.set(true);
    this.api.deleteConnection(c.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.deleteTarget.set(null);
        this.notice.set({ ok: true, text: `${c.institutionName} foi apagada da sua lista.` });
        this.load();
      },
      error: (err: unknown) => { this.deleting.set(false); this.deleteTarget.set(null); this.notice.set({ ok: false, text: errorMessage(err) }); },
    });
  }

  protected toggleEvents(c: Connection): void {
    if (this.openEvents() === c.id) { this.openEvents.set(null); return; }
    this.openEvents.set(c.id);
    this.api.connectionEvents(c.id).subscribe({ next: e => this.events.update(m => ({ ...m, [c.id]: e })) });
  }

  private setBusy(id: string, on: boolean): void {
    this.busy.update(s => { const n = new Set(s); if (on) n.add(id); else n.delete(id); return n; });
  }
}
