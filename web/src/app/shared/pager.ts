import { Component, input, model } from '@angular/core';

@Component({
  selector: 'app-pager',
  template: `<div class="acc">
    <button type="button" [disabled]="page() === 1" (click)="page.set(page() - 1)">Anterior</button>
    <button type="button" [disabled]="page() * size() >= total()" (click)="page.set(page() + 1)">Siguiente</button>
    <span class="gr">{{ total() ? (page() - 1) * size() + 1 : 0 }} a {{ min(total(), page() * size()) }} de {{ total() }}</span>
  </div>`,
})
export class Pager {
  readonly page = model.required<number>();
  readonly total = input.required<number>();
  readonly size = input(15);
  protected readonly min = Math.min;
}
