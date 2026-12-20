import { Component, input } from '@angular/core';

/** Marca do ORLESS: escudo com cartão e check. `tone` define a cor do texto conforme o fundo. */
@Component({
  selector: 'app-logo',
  template: `
    <span class="logo" role="img" aria-label="ORLESS">
      <svg [attr.width]="size()" [attr.height]="size() * 1.12" viewBox="0 0 64 72" aria-hidden="true">
        <defs>
          <linearGradient id="orShield" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stop-color="#3B72F6" />
            <stop offset="1" stop-color="#7FB0FF" />
          </linearGradient>
        </defs>
        <path d="M32 5 L58 15 V34 C58 50 46 61 32 67 C18 61 6 50 6 34 V15 Z" fill="rgba(59,114,246,0.12)" stroke="url(#orShield)" stroke-width="4" stroke-linejoin="round" />
        <rect x="16" y="24" width="32" height="22" rx="4" [attr.fill]="tone() === 'light' ? '#EAF0FB' : '#0F2557'" />
        <rect x="16" y="29" width="32" height="4" [attr.fill]="tone() === 'light' ? '#0F2557' : '#EAF0FB'" />
        <rect x="20" y="38" width="10" height="3.5" rx="1.5" [attr.fill]="tone() === 'light' ? '#0F2557' : '#EAF0FB'" />
        <circle cx="45" cy="46" r="9.5" fill="#12B981" [attr.stroke]="tone() === 'light' ? '#0A1A3F' : '#FFFFFF'" stroke-width="2.5" />
        <path d="M40.3 46.2 L43.7 49.6 L49.7 42.6" fill="none" stroke="#fff" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" />
      </svg>
      @if (showText()) {
        <span class="logo-text" [class.dark]="tone() === 'dark'" [style.font-size.px]="size() * 0.62">ORLESS</span>
      }
    </span>
  `,
  styles: `
    .logo { display: inline-flex; align-items: center; gap: .6rem; }
    .logo-text { font-family: 'Manrope', system-ui, sans-serif; font-weight: 800; letter-spacing: .08em; color: #fff; line-height: 1; }
    .logo-text.dark { color: #0A1A3F; }
  `,
})
export class Logo {
  readonly size = input(34);
  readonly showText = input(true);
  readonly tone = input<'light' | 'dark'>('light');
}
