import { Component, computed, inject, signal } from '@angular/core';
import { Ui } from '../core/ui';

const fold = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

@Component({
  selector: 'app-channel-select',
  template: `<details #box>
    <summary>Canal: <b>{{ ui.channel() || 'Todos los canales' }}</b></summary>
    <div class="pop">
      <input type="search" placeholder="Buscar canal" aria-label="Buscar canal" (input)="term.set($any($event.target).value)" />
      <div class="options">
        @for (o of options(); track o.value) {
          <button type="button" [attr.aria-pressed]="o.value === ui.channel()" (click)="ui.channel.set(o.value); box.open = false">
            {{ o.label }}<span>{{ o.count }}</span>
          </button>
        }
      </div>
    </div>
  </details>`,
  styles: `
    :host { display: inline-block; position: relative; margin: 0 10px 14px 0; }
    summary { cursor: pointer; background: var(--soft); border-radius: 8px; padding: 7px 14px; list-style: none; }
    summary::after { content: ' ▾'; }
    .pop { position: absolute; z-index: 2; width: 270px; margin-top: 6px; background: #fff; border: 1px solid var(--line); border-radius: 10px; padding: 8px; box-shadow: 0 8px 24px #10142a22; }
    input { width: 100%; margin-bottom: 6px; }
    .options { max-height: 240px; overflow: auto; }
    button { display: flex; justify-content: space-between; width: 100%; background: none; font-weight: 400; padding: 7px 10px; }
    button[aria-pressed=true] { background: var(--soft); font-weight: 700; }
    span { color: var(--gr); }
  `,
})
export class ChannelSelect {
  protected readonly ui = inject(Ui);
  protected readonly term = signal('');
  protected readonly options = computed(() => {
    const list = this.ui.channels.value() ?? [];
    return [
      { value: '', label: 'Todos los canales', count: list.reduce((t, c) => t + c.orders, 0) },
      ...list.map((c) => ({ value: c.name, label: c.name, count: c.orders })),
    ].filter((o) => fold(o.label).includes(fold(this.term())));
  });
}
