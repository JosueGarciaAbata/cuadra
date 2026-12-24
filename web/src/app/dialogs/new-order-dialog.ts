import { Component, inject } from '@angular/core';
import { Api } from '../core/api';
import { Ui } from '../core/ui';
import { Modal } from '../shared/modal';

@Component({
  selector: 'app-new-order-dialog',
  imports: [Modal],
  template: `<app-modal (closed)="ui.creatingOrder.set(false)">
    <h3>Nueva orden</h3>
    <form class="acc" (submit)="$event.preventDefault(); create(customer.value, amount.valueAsNumber, channel.value)">
      <input #customer required placeholder="Cliente" aria-label="Cliente" />
      <input #amount required type="number" min="0.01" step="0.01" placeholder="Monto" aria-label="Monto" />
      <select #channel required aria-label="Canal">
        @for (c of ui.channels.value(); track c.name) { <option [value]="c.name">{{ c.name }}</option> }
      </select>
      <button class="primary" [disabled]="ui.busy()">Crear orden</button>
      <button type="button" (click)="ui.creatingOrder.set(false)">Cancelar</button>
    </form>
    @if (ui.toast()) { <p role="status"><b>{{ ui.toast() }}</b></p> }
  </app-modal>`,
})
export class NewOrderDialog {
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);

  protected create(customer: string, amount: number, channel: string) {
    if (!customer.trim() || !(amount > 0) || !channel) return;
    this.ui.run(
      this.api.createOrder(customer.trim(), amount, channel),
      (o) => `Orden #${o.number} creada, esperando el pago`,
      () => this.ui.creatingOrder.set(false),
    );
  }
}
