import { Component, computed, inject, input } from '@angular/core';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { STATUS, canApprove, day, initials, isPending, money, needsReason } from '../core/logic';
import { Order } from '../core/models';
import { Ui } from '../core/ui';

@Component({
  selector: 'app-exception-item',
  host: { class: 'item' },
  template: `<span class="av">{{ initials(order().customer) }}</span>
    <div class="body">
      <b>{{ order().customer }}</b>&ngsp;
      <span class="gr">orden #{{ order().number }}, {{ money(order().amount) }}, {{ day(order().date) }}, {{ order().channel }}</span>
      &ngsp;<span class="tag {{ status().css }}">{{ status().label }}</span>
      <div>{{ suggestion() || status().hint }}</div>
      <div class="acc">
        @if (auth.canEdit() && isPending(order())) {
          @if (canApprove(order())) {
            <button type="button" class="primary" [disabled]="ui.busy()" (click)="approve()">Aprobar</button>
          }
          <button type="button" (click)="open()">Rechazar</button>
        }
        <button type="button" (click)="open()">Ver detalle</button>
      </div>
    </div>`,
})
export class ExceptionItem {
  readonly order = input.required<Order>();
  readonly suggestion = input('');
  protected readonly auth = inject(Auth);
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly status = computed(() => STATUS[this.order().status]);
  protected readonly money = money;
  protected readonly day = day;
  protected readonly initials = initials;
  protected readonly isPending = isPending;
  protected readonly canApprove = canApprove;

  protected open() {
    this.ui.orderId.set(this.order().id);
  }

  protected approve() {
    const order = this.order();
    // With an amount difference the reason is mandatory, so decide inside the detail dialog.
    if (needsReason(order, true)) return this.open();
    this.ui.run(this.api.decide(order.id, true, null), `Orden #${order.number}: aprobado`);
  }
}
