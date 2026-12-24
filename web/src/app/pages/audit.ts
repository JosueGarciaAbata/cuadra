import { Component, inject, signal } from '@angular/core';
import { tap } from 'rxjs';
import { Api } from '../core/api';
import { dateTime, initials } from '../core/logic';
import { query } from '../core/query';
import { Pager } from '../shared/pager';
import { State } from '../shared/state';

@Component({
  selector: 'app-audit',
  imports: [Pager, State],
  template: `<h2>Auditoría</h2>
    <section class="box">
      <app-state [query]="audit" />
      @if (audit.value(); as data) {
        @for (a of data.items; track $index) {
          <div class="item"><span class="av">{{ initials(a.actor) }}</span>
            <div><b>{{ a.actor }}</b>&ngsp;<span class="gr">{{ dateTime(a.at) }}</span><div>{{ a.action }}</div></div></div>
        } @empty { <p class="gr">Sin registros.</p> }
        <app-pager [(page)]="page" [total]="data.total" [size]="size()" />
      }
    </section>`,
})
export class Audit {
  private readonly api = inject(Api);
  protected readonly page = signal(1);
  /** The contract has no pageSize: the length of page 1 tells it. */
  protected readonly size = signal(1);
  protected readonly audit = query(
    () => this.page(),
    (page) => this.api.audit(page).pipe(tap((r) => page === 1 && this.size.set(r.items.length || 1))),
  );
  protected readonly initials = initials;
  protected readonly dateTime = dateTime;
}
