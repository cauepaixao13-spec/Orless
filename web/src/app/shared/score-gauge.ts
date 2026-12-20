import { Component, computed, input } from '@angular/core';
import { RiskLevel } from '../core/models';

/** Medidor circular da pontuação de risco (0 a 100). A cor segue o nível, usada com moderação. */
@Component({
  selector: 'app-score-gauge',
  template: `
    <div class="gauge" [style.width.px]="size()" [style.height.px]="size()" role="img" [attr.aria-label]="'Pontuação de risco ' + score() + ' de 100'">
      <svg viewBox="0 0 100 100" width="100%" height="100%">
        <circle cx="50" cy="50" r="42" fill="none" stroke="var(--line)" stroke-width="9" />
        <circle cx="50" cy="50" r="42" fill="none" [attr.stroke]="color()" stroke-width="9" stroke-linecap="round"
                [attr.stroke-dasharray]="dash()" transform="rotate(-90 50 50)" />
      </svg>
      <div class="gauge-label"><strong [style.font-size.px]="size() * 0.3">{{ score() }}</strong><span>de 100</span></div>
    </div>
  `,
})
export class ScoreGauge {
  readonly score = input.required<number>();
  readonly level = input<RiskLevel>('Medium');
  readonly size = input(120);

  private static readonly C = 2 * Math.PI * 42;
  protected readonly dash = computed(() => `${(Math.min(Math.max(this.score(), 0), 100) / 100) * ScoreGauge.C} ${ScoreGauge.C}`);
  protected readonly color = computed(() => (this.level() === 'High' ? 'var(--red-600)' : 'var(--amber-600)'));
}
