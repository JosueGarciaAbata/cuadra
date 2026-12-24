import { Component, computed, inject, input, output, signal } from '@angular/core';
import { Api } from '../core/api';
import { day, money } from '../core/logic';
import { Line, Order } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { Modal } from '../shared/modal';
import { State } from '../shared/state';

@Component({
  selector: 'app-match-dialog',
  imports: [Modal, State],
  template: `<app-modal (closed)="closed.emit()">
    <h3>Cruzar ingreso de {{ money(line().amount) }}</h3>
    <p class="gr">{{ day(line().date) }}, {{ line().channel }}, {{ line().description }}. Elige una o varias órdenes (un depósito puede pagar un lote).</p>
    <input type="search" placeholder="Buscar orden o cliente" aria-label="Buscar orden o cliente" (input)="term.set($any($event.target).value)" />
    <app-state [query]="orders" />
    @if (orders.value(); as page) {
      <div class="list">
        @for (o of page.items; track o.id) {
          <label><input type="checkbox" [checked]="selected().has(o.id)" (change)="toggle(o)" />
            #{{ o.number }} {{ o.customer }} <span class="gr">{{ day(o.date) }}, {{ o.channel }}</span><b>{{ money(o.amount) }}</b></label>
        } @empty {
          <p class="gr">No hay órdenes pendientes.</p>
        }
      </div>
      @if (page.total > page.items.length) { <p class="gr">Hay más órdenes: usa la búsqueda.</p> }
    }
    <p>Seleccionadas: <b>{{ selected().size }}</b>, suman <b>{{ money(total()) }}</b> de {{ money(line().amount) }}.</p>
    <form class="acc" (submit)="$event.preventDefault(); save(reason.value)">
      <input #reason required placeholder="Motivo del cruce" aria-label="Motivo del cruce" />
      <button class="primary" [disabled]="!selected().size || ui.busy()">Cruzar</button>
      <button type="button" (click)="closed.emit()">Cancelar</button>
    </form>
    @if (ui.toast()) { <p role="status"><b>{{ ui.toast() }}</b></p> }
  </app-modal>`,
  styles: `
    input[type=search] { width: 100%; }
    .list { max-height: 260px; overflow: auto; margin-top: 8px; }
    label { display: flex; gap: 8px; align-items: center; padding: 7px 0; border-bottom: 1px solid var(--soft); cursor: pointer; }
    label b { margin-left: auto; }
    form input { flex: 1; min-width: 200px; }
  `,
})
export class MatchDialog {
  readonly line = input.required<Line>();
  readonly closed = output();
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly term = signal('');
  protected readonly orders = query(
    () => this.term().trim(),
    (search) => this.api.orders({ filter: 'pending', search, pageSize: 100 }),
  );
  /** Kept by id so a selection survives a new search. */
  protected readonly selected = signal(new Map<number, Order>());
  protected readonly total = computed(() => [...this.selected().values()].reduce((t, o) => t + o.amount, 0));
  protected readonly money = money;
  protected readonly day = day;

  protected toggle(order: Order) {
    const next = new Map(this.selected());
    if (!next.delete(order.id)) next.set(order.id, order);
    this.selected.set(next);
  }

  protected save(reason: string) {
    if (!reason.trim() || !this.selected().size) return;
    this.ui.run(
      this.api.matchLine(this.line().id, [...this.selected().keys()], reason.trim()),
      'Ingreso cruzado',
      () => this.closed.emit(),
    );
  }
}
