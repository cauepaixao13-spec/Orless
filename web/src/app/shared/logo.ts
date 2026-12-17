import { Component, input } from '@angular/core';

/** Marca do OR-: escudo com cartão e check, mais o texto. Recriada em SVG a partir da identidade visual. */
@Component({
  selector: 'app-logo',
  template: `
    <span class="logo" role="img" aria-label="OR-">
      <svg [attr.width]="size()" [attr.height]="size() * 1.12" viewBox="0 0 64 72" aria-hidden="true">
        <defs>
          <linearGradient id="orShield" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stop-color="#027BFE" />
            <stop offset="1" stop-color="#1CF7DB" />
          </linearGradient>
        </defs>
        <path d="M32 5 L58 15 V34 C58 50 46 61 32 67 C18 61 6 50 6 34 V15 Z"
              fill="rgba(2,123,254,0.10)" stroke="url(#orShield)" stroke-width="4" stroke-linejoin="round" />
        <rect x="16" y="24" width="32" height="22" rx="4" fill="#EAF0FB" />
        <rect x="16" y="29" width="32" height="4" fill="#0B1B3F" />
        <rect x="20" y="38" width="10" height="3.5" rx="1.5" fill="#0B1B3F" />
        <circle cx="45" cy="46" r="9.5" fill="#1CF7DB" stroke="#01081D" stroke-width="2.5" />
        <path d="M40.3 46.2 L43.7 49.6 L49.7 42.6" fill="none" stroke="#01081D" stroke-width="2.6"
              stroke-linecap="round" stroke-linejoin="round" />
      </svg>
      @if (showText()) {
        <span class="logo-text" [style.font-size.px]="size() * 0.8">OR<span class="dash">-</span></span>
      }
    </span>
  `,
  styles: `
    .logo { display: inline-flex; align-items: center; gap: .55rem; }
    .logo-text { font-family: 'Space Grotesk', system-ui, sans-serif; font-weight: 700; letter-spacing: .02em; color: #fff; line-height: 1; }
    .dash { color: #1CF7DB; }
  `,
})
export class Logo {
  readonly size = input(36);
  readonly showText = input(true);
}
