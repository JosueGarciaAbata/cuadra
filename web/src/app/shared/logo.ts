import { Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `<svg viewBox="0 0 64 64" aria-hidden="true">
      <path d="M8 8h34v14H22v20H8z" [attr.fill]="dark() ? '#fff' : '#10142a'" />
      <path d="M56 56H22V42h20V22h14z" fill="#4f6bff" />
    </svg>
    <b>Cuadra</b>`,
  styles: `
    :host { display: inline-flex; gap: 8px; align-items: center; font-size: 22px; letter-spacing: -.01em; }
    svg { width: 30px; height: 30px; }
  `,
})
export class Logo {
  /** True when drawn over a dark background. */
  readonly dark = input(false);
}
