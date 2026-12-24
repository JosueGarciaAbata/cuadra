import { Component, computed, inject } from '@angular/core';
import { Api } from '../core/api';
import { STATUS, day, money } from '../core/logic';
import { query } from '../core/query';
import { BarChart, ColumnChart, DonutChart, LineChart } from '../shared/charts';
import { State } from '../shared/state';

const TYPES = {
  Gateway: { label: 'Pasarelas', color: '#3a52e0' },
  Bank: { label: 'Bancos', color: '#0f8f7a' },
  Wallet: { label: 'Billetera', color: '#c2620c' },
};

@Component({
  selector: 'app-metrics',
  imports: [BarChart, ColumnChart, DonutChart, LineChart, State],
  template: `<h2>Métricas</h2>
    <app-state [query]="metrics" />
    @if (view(); as v) {
      <div class="two">
        <section class="box"><h3>Conciliado por semana</h3>
          @if (v.weekly.length) { <app-line-chart [data]="v.weekly" [format]="pct" /> } @else { <p class="gr">Sin datos.</p> }
        </section>
        <section class="box"><h3>Excepciones abiertas por causa</h3>
          @if (v.causes.length) { <app-bar-chart [data]="v.causes" /> } @else { <p class="gr">No hay excepciones abiertas.</p> }
        </section>
        <section class="box"><h3>Propuestas del agente aprobadas</h3>
          @if (v.approval.length) {
            <app-line-chart [data]="v.approval" [format]="pct" /><p class="gr">Sirve para saber si la IA acierta.</p>
          } @else { <p class="gr">El agente aún no tiene propuestas decididas.</p> }
        </section>
        <section class="box"><h3>Costo del agente por día</h3>
          @if (v.cost.length) { <app-column-chart [data]="v.cost" [format]="cost" /> } @else { <p class="gr">Sin llamadas al agente.</p> }
          <p class="gr">Total del mes: {{ cost(v.monthCost) }} en {{ v.calls }} llamadas.</p>
        </section>
        <section class="box"><h3>Resultado del cruce</h3><app-donut-chart [data]="v.outcomes" [format]="orders" /></section>
        <section class="box"><h3>Dinero recibido por tipo de canal</h3><app-donut-chart [data]="v.byType" [format]="money" /></section>
        <section class="box"><h3>Por canal</h3>
          <app-state [query]="dashboard" />
          @for (c of dashboard.value()?.channels; track c.name) {
            <div>{{ c.name }} <span class="gr">{{ c.matched }} de {{ c.total }} cuadran</span>
              <div class="bar"><i [style.width.%]="c.total ? (c.matched / c.total) * 100 : 0"></i></div></div>
          }
        </section>
      </div>
    }`,
})
export class MetricsPage {
  private readonly api = inject(Api);
  protected readonly metrics = query(() => true, () => this.api.metrics());
  protected readonly dashboard = query(() => true, () => this.api.dashboard(''));
  protected readonly view = computed(() => {
    const m = this.metrics.value();
    return m && {
      weekly: m.weekly.map((w) => ({ label: w.label, value: w.matchedPct })),
      causes: m.causes.map((c) => ({ label: STATUS[c.status].label, value: c.count })),
      approval: m.agent.approvalWeekly.map((w) => ({ label: w.label, value: w.pct })),
      cost: m.agent.costDaily.map((c) => ({ label: day(c.date), value: c.cost })),
      monthCost: m.agent.monthCost,
      calls: m.agent.calls,
      outcomes: [
        { label: 'Cuadran', value: m.outcomes.matched, color: 'var(--ok)' },
        { label: 'Por revisar', value: m.outcomes.review, color: '#d99a00' },
        { label: 'Problemas', value: m.outcomes.problems, color: 'var(--mal)' },
      ],
      byType: m.byType.map((t) => ({ ...TYPES[t.type], value: t.amount })),
    };
  });
  protected readonly money = money;
  protected readonly pct = (v: number) => `${v}%`;
  protected readonly orders = (v: number) => `${v} órdenes`;
  /** Agent calls cost fractions of a cent. */
  protected readonly cost = (v: number) => money(v, v > 0 && v < 0.1 ? 4 : 2);
}
