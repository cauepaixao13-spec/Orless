import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { DailyPoint } from '../core/models';

interface Bar { x: number; y: number; w: number; h: number; alert: boolean; tip: string; }

/** Atividade monitorada dos últimos 30 dias (saídas por dia). Dias com alerta aparecem em destaque. */
@Component({
  selector: 'app-activity-chart',
  imports: [DatePipe],
  template: `
    <div class="chart">
      <svg [attr.viewBox]="'0 0 ' + W + ' ' + (H + 26)" role="img" aria-label="Gráfico de saídas diárias; barras em destaque têm alerta">
        @for (g of grid; track g) { <line x1="0" [attr.x2]="W" [attr.y1]="g" [attr.y2]="g" class="chart-grid" /> }
        @for (b of bars(); track $index) {
          <rect [attr.x]="b.x" [attr.y]="b.y" [attr.width]="b.w" [attr.height]="b.h" rx="3" [class]="b.alert ? 'bar bar-alert' : 'bar'">
            <title>{{ b.tip }}</title>
          </rect>
        }
        @if (points().length) {
          <text x="0" [attr.y]="H + 18" class="chart-axis">{{ points()[0].date | date: 'dd/MM' }}</text>
          <text [attr.x]="W" [attr.y]="H + 18" text-anchor="end" class="chart-axis">{{ points()[points().length - 1].date | date: 'dd/MM' }}</text>
        }
      </svg>
      <div class="chart-legend"><span class="dot dot-blue"></span> Saídas do dia <span class="dot dot-red"></span> Dia com alerta</div>
    </div>
  `,
})
export class ActivityChart {
  readonly points = input.required<DailyPoint[]>();

  protected readonly W = 720;
  protected readonly H = 170;
  protected readonly grid = [0.25, 0.5, 0.75, 1].map(f => Math.round(this.H * f));

  protected readonly bars = computed<Bar[]>(() => {
    const pts = this.points();
    if (!pts.length) return [];
    const max = Math.max(...pts.map(p => p.outflow), 1);
    const slot = this.W / pts.length;
    return pts.map((p, i) => {
      const h = p.outflow > 0 ? Math.max((p.outflow / max) * (this.H - 10), 4) : 2;
      const money = p.outflow.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
      const day = p.date.split('-').reverse().join('/');
      return {
        x: i * slot + 3, w: Math.max(slot - 6, 3), h, y: this.H - h, alert: p.alerts > 0,
        tip: `${day}: ${money} em ${p.debits} saída(s)${p.alerts ? ` · ${p.alerts} alerta(s)` : ''}`,
      };
    });
  });
}
