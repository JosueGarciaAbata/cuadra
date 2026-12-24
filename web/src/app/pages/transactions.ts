import { Component, inject, linkedSignal, signal } from '@angular/core';
import { forkJoin, map } from 'rxjs';
import { Api } from '../core/api';
import { STATUS, day, download, errorMessage, money } from '../core/logic';
import { OrderFilter } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { ChannelSelect } from '../shared/channel-select';
import { Pager } from '../shared/pager';
import { State } from '../shared/state';

const FILTERS: { key: OrderFilter; label: string }[] = [
  { key: 'all', label: 'Todas' },
  { key: 'matched', label: 'Cuadran' },
  { key: 'review', label: 'Por revisar' },
  { key: 'problems', label: 'Problemas' },
];

@Component({
  selector: 'app-transactions',
  imports: [ChannelSelect, Pager, State],
  template: `<h2>Transacciones</h2>
    <div class="chips">
      @for (f of FILTERS; track f.key) {
        <button type="button" [attr.aria-pressed]="filter() === f.key" (click)="filter.set(f.key)">
          {{ f.label }} @if (counts.value(); as c) { ({{ c[$index] }}) }
        </button>
      }
      <button type="button" (click)="exportCsv()">Exportar CSV</button>
    </div>
    <app-channel-select />
    <section class="box">
      <app-state [query]="orders" />
      @if (orders.value(); as data) {
        <div class="scroll">
          <table>
            <tr><th>Orden</th><th>Fecha</th><th>Cliente</th><th class="n">Debe</th><th>Canal</th><th>Pagador en banco</th><th class="n">Entró</th><th class="n">Puntaje</th><th>Estado</th></tr>
            @for (o of data.items; track o.id) {
              <tr class="click" tabindex="0" (click)="ui.orderId.set(o.id)" (keydown.enter)="ui.orderId.set(o.id)">
                <td>#{{ o.number }}</td><td>{{ day(o.date) }}</td><td>{{ o.customer }}</td><td class="n">{{ money(o.amount) }}</td>
                <td>{{ o.channel }}</td><td>{{ o.payer ?? 'Sin línea' }}</td>
                <td class="n">{{ o.received === null ? '' : money(o.received) }}</td><td class="n">{{ o.score?.toFixed(2) }}</td>
                <td><span class="tag {{ STATUS[o.status].css }}">{{ STATUS[o.status].label }}</span></td>
              </tr>
            }
          </table>
        </div>
        @if (!data.items.length) { <p class="gr">No hay órdenes con este filtro.</p> }
        <app-pager [(page)]="page" [total]="data.total" />
      }
    </section>`,
})
export class Transactions {
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly filter = signal<OrderFilter>('all');
  /** Back to page 1 whenever a filter changes. */
  protected readonly page = linkedSignal({
    source: () => [this.filter(), this.ui.channel(), this.ui.debouncedSearch()],
    computation: () => 1,
  });
  protected readonly orders = query(
    () => ({ filter: this.filter(), channel: this.ui.channel(), search: this.ui.debouncedSearch(), page: this.page() }),
    (q) => this.api.orders(q),
  );
  protected readonly counts = query(
    () => ({ channel: this.ui.channel(), search: this.ui.debouncedSearch() }),
    (q) => forkJoin(FILTERS.map((f) => this.api.orders({ ...q, filter: f.key, pageSize: 1 }).pipe(map((p) => p.total)))),
  );
  protected readonly FILTERS = FILTERS;
  protected readonly STATUS = STATUS;
  protected readonly money = money;
  protected readonly day = day;

  protected exportCsv() {
    this.api.exportOrders().subscribe({
      next: (blob) => {
        download(blob, 'conciliacion.csv');
        this.ui.notify('CSV descargado');
      },
      error: (e) => this.ui.notify(errorMessage(e)),
    });
  }
}
