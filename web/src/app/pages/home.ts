import { Component, computed, inject } from '@angular/core';
import { Api } from '../core/api';
import { dateTime, initials, money, periodLabel } from '../core/logic';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { ChannelSelect } from '../shared/channel-select';
import { LineChart } from '../shared/charts';
import { ExceptionItem } from '../shared/exception-item';
import { State } from '../shared/state';

@Component({
  selector: 'app-home',
  imports: [ChannelSelect, LineChart, ExceptionItem, State],
  template: `@if (data.value(); as d) {
      <div class="banner">
        <p>{{ d.merchant }}</p>
        <span>{{ periodLabel(d.period) }}. {{ d.kpis.pending }} pagos esperan tu decisión.</span>
      </div>
    }
    <app-channel-select />
    <app-state [query]="data" />
    @if (data.value(); as d) {
      <div class="kpis">
        <div class="box kpi"><small>Conciliado</small><strong class="ok">{{ d.kpis.matchedPct }}%</strong><small>{{ d.kpis.matchedAuto }} solas, {{ d.kpis.matchedHuman }} con ayuda humana</small></div>
        <div class="box kpi"><small>Entró al banco</small><strong>{{ money(d.kpis.received) }}</strong><small>{{ periodLabel(d.period).toLowerCase() }}</small></div>
        <div class="box kpi"><small>Dinero sin explicar</small><strong class="mal">{{ money(d.kpis.unexplained) }}</strong><small>en órdenes pendientes</small></div>
        <div class="box kpi"><small>Pendientes</small><strong class="rev">{{ d.kpis.pending }}</strong><small>órdenes por decidir</small></div>
        <div class="box kpi"><small>Excepción más antigua</small><strong>{{ d.kpis.pending ? d.kpis.oldestDays + ' días' : 'Ninguna' }}</strong><small>sin resolver</small></div>
      </div>
      <div class="cols">
        <div class="stack">
          <section class="box"><h3>Ingresos por día</h3>
            @if (daily().length) {
              <app-line-chart [data]="daily()" [format]="money" [area]="true" [every]="3" [width]="1100" />
            } @else { <p class="gr">Todavía no hay ingresos.</p> }
          </section>
          <section class="box"><h3>Necesitan tu decisión</h3>
            @for (a of attention(); track a.order.id) {
              <app-exception-item [order]="a.order" [suggestion]="a.suggestion" />
            } @empty { <p class="gr">No hay nada pendiente con este filtro.</p> }
          </section>
        </div>
        <div class="stack">
          <section class="box"><h3>Cuadre del mes</h3>
            <table>
              <tr><th>Concepto</th><th class="n">Monto</th></tr>
              <tr><td>Vendido según órdenes</td><td class="n">{{ money(d.reconciliation.sold) }}</td></tr>
              <tr><td>Menos dinero que nunca llegó</td><td class="n">{{ money(d.reconciliation.missing) }}</td></tr>
              <tr><td>Menos comisiones y faltantes</td><td class="n">{{ money(d.reconciliation.shortfall) }}</td></tr>
              <tr><td>Más cobros duplicados</td><td class="n">{{ money(d.reconciliation.duplicates) }}</td></tr>
              <tr><td>Más ingresos sin orden</td><td class="n">{{ money(d.reconciliation.unknown) }}</td></tr>
              <tr><td><b>Entró al banco</b></td><td class="n"><b>{{ money(d.reconciliation.received) }}</b></td></tr>
            </table>
          </section>
          <section class="box"><h3>Por canal</h3>
            <div class="channels">
              @for (c of d.channels; track c.name) {
                <div>{{ c.name }} <span class="gr">{{ c.matched }} de {{ c.total }} cuadran</span>
                  <div class="bar"><i [style.width.%]="c.total ? (c.matched / c.total) * 100 : 0"></i></div></div>
              } @empty { <p class="gr">Sin canales.</p> }
            </div>
          </section>
          <section class="box"><h3>Actividad</h3>
            @for (a of d.activity; track $index) {
              <div class="item"><span class="av">{{ initials(a.actor) }}</span>
                <div><b>{{ a.actor }}</b>&ngsp;<span class="gr">{{ dateTime(a.at) }}</span><div>{{ a.action }}</div></div></div>
            } @empty { <p class="gr">Sin actividad.</p> }
          </section>
        </div>
      </div>
    }`,
  styles: `
    .banner { border-radius: 16px; padding: 26px 32px; margin-bottom: 22px; color: #fff;
      background: radial-gradient(70% 130% at 55% 0, #3a52e0 0, #3a52e055 30%, transparent 68%), linear-gradient(#212743, #10142a); }
    .banner p { font-size: 36px; font-weight: 700; line-height: 1.1; margin: 0; }
    .banner span { color: #d6dbe8; }
    .channels { max-height: 230px; overflow: auto; }
  `,
})
export class Home {
  private readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly data = query(() => this.ui.channel(), (channel) => this.api.dashboard(channel));
  protected readonly daily = computed(() =>
    (this.data.value()?.daily ?? []).map((d) => ({ label: String(+d.date.slice(8, 10)), value: d.amount })),
  );
  protected readonly attention = computed(() => {
    const term = this.ui.search().trim().toLowerCase();
    return (this.data.value()?.attention ?? []).filter(({ order }) =>
      `${order.number} ${order.customer} ${order.payer ?? ''}`.toLowerCase().includes(term),
    );
  });
  protected readonly money = money;
  protected readonly dateTime = dateTime;
  protected readonly initials = initials;
  protected readonly periodLabel = periodLabel;
}
