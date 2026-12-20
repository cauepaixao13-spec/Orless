import { Component, input, output } from '@angular/core';
import { Icon } from './icon';

/** Janela de confirmação acessível (fecha com Esc e clicando fora). */
@Component({
  selector: 'app-modal',
  imports: [Icon],
  host: { '(document:keydown.escape)': 'closed.emit()' },
  template: `
    @if (open()) {
      <div class="modal-backdrop" (click)="closed.emit()">
        <div class="modal" role="dialog" aria-modal="true" [attr.aria-label]="title()" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <h2>{{ title() }}</h2>
            <button type="button" class="icon-btn" aria-label="Fechar" (click)="closed.emit()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body"><ng-content /></div>
        </div>
      </div>
    }
  `,
})
export class Modal {
  readonly open = input(false);
  readonly title = input('');
  readonly closed = output<void>();
}
