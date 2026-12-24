import { Component, input } from '@angular/core';
import { Query } from '../core/query';

/** Loading and error states of a query. The caller renders the data and empty states. */
@Component({
  selector: 'app-state',
  template: `@if (query().error()) {
      <p class="error" role="alert">{{ query().error() }} <button type="button" (click)="query().reload()">Reintentar</button></p>
    } @else if (query().value() === undefined) {
      <p class="gr" role="status">Cargando…</p>
    }`,
})
export class State {
  readonly query = input.required<Query<unknown>>();
}
