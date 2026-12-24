import { Component, computed, inject, linkedSignal } from '@angular/core';
import { Api } from '../core/api';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { ChannelSelect } from '../shared/channel-select';
import { ColumnChart } from '../shared/charts';
import { ExceptionItem } from '../shared/exception-item';
import { Pager } from '../shared/pager';
import { State } from '../shared/state';

@Component({
  selector: 'app-exceptions',
  imports: [ChannelSelect, ColumnChart, ExceptionItem, Pager, State],
  template: `<h2>Excepciones</h2>
    <app-channel-select />
    <section class="box">
      <h3>Antigüedad de lo pendiente @if (ui.channel()) { <small class="gr">(todos los canales)</small> }</h3>
      <app-state [query]="metrics" />
      @if (metrics.value()) { <app-column-chart [data]="aging()" /> }
    </section>
    <section class="box">
      <app-state [query]="orders" />
      @if (orders.value(); as data) {
        @for (o of data.items; track o.id) {
          <app-exception-item [order]="o" />
        } @empty { <p class="gr">No hay nada pendiente con este filtro.</p> }
        <app-pager [(page)]="page" [total]="data.total" />
      }
    </section>`,
})
export class Exceptions {
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly page = linkedSignal({
    source: () => [this.ui.channel(), this.ui.debouncedSearch()],
    computation: () => 1,
  });
  protected readonly orders = query(
    () => ({ channel: this.ui.channel(), search: this.ui.debouncedSearch(), page: this.page() }),
    (q) => this.api.orders({ ...q, filter: 'pending' }),
  );
  protected readonly metrics = query(() => true, () => this.api.metrics());
  protected readonly aging = computed(() =>
    (this.metrics.value()?.aging ?? []).map((a) => ({ label: a.label, value: a.count })),
  );
}
