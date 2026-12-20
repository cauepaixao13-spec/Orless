import { Component, computed, input, output } from '@angular/core';
import { Icon, IconName } from './icon';

export type StateKind = 'loading' | 'empty' | 'error' | 'offline' | 'unavailable';

/** Estados de tela padronizados: carregando, vazio, erro, sem conexão e provedor indisponível. */
@Component({
  selector: 'app-state',
  imports: [Icon],
  template: `
    <div class="state" [class]="'state ' + kind()" [attr.role]="kind() === 'loading' ? 'status' : null">
      @if (kind() === 'loading') {
        <div class="spinner" aria-hidden="true"></div>
        <p class="state-text">{{ title() || 'Carregando…' }}</p>
      } @else {
        <div class="state-icon"><app-icon [name]="icon()" [size]="26" /></div>
        <h3>{{ title() }}</h3>
        @if (text()) { <p class="state-text">{{ text() }}</p> }
        @if (actionLabel()) { <button type="button" class="btn btn-primary" (click)="action.emit()">{{ actionLabel() }}</button> }
      }
    </div>
  `,
})
export class StateBlock {
  readonly kind = input<StateKind>('empty');
  readonly title = input('');
  readonly text = input('');
  readonly actionLabel = input('');
  readonly action = output<void>();

  protected readonly icon = computed<IconName>(() => {
    switch (this.kind()) {
      case 'error': return 'warning';
      case 'offline': return 'wifiOff';
      case 'unavailable': return 'server';
      default: return 'inbox';
    }
  });
}
