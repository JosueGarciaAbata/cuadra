import { Injectable, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Observable, debounceTime, finalize } from 'rxjs';
import { Api } from './api';
import { errorMessage } from './logic';
import { dataVersion, query } from './query';

/** State shared by the shell and the pages. Only inject it behind the login. */
@Injectable({ providedIn: 'root' })
export class Ui {
  private api = inject(Api);

  readonly channel = signal('');
  readonly search = signal('');
  readonly debouncedSearch = toSignal(toObservable(this.search).pipe(debounceTime(250)), { initialValue: '' });
  readonly orderId = signal<number | null>(null);
  readonly creatingOrder = signal(false);
  readonly toast = signal('');
  readonly busy = signal(false);
  readonly channels = query(() => true, () => this.api.channels());
  private timer?: ReturnType<typeof setTimeout>;

  notify(message: string) {
    this.toast.set(message);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.toast.set(''), 3500);
  }

  /** Runs a write: blocks double submits, reports the result and reloads data. */
  run<T>(request: Observable<T>, message: string | ((result: T) => string), done?: () => void) {
    this.busy.set(true);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: (result) => {
        dataVersion.update((v) => v + 1);
        this.notify(typeof message === 'string' ? message : message(result));
        done?.();
      },
      error: (error) => this.notify(errorMessage(error)),
    });
  }
}
