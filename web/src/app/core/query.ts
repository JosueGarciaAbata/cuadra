import { computed, effect, linkedSignal, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { errorMessage } from './logic';

/** Bumped after every write, so all open queries reload. */
export const dataVersion = signal(0);

/** rxResource that keeps the previous value while reloading. Call in an injection context. */
export function query<P, T>(params: () => P, stream: (params: P) => Observable<T>) {
  const res = rxResource({ params, stream: ({ params }) => stream(params as P) });
  let seen = dataVersion();
  effect(() => {
    const version = dataVersion();
    if (version !== seen) {
      seen = version;
      untracked(() => res.reload());
    }
  });
  const value = linkedSignal<{ failed: boolean; data: T | undefined }, T | undefined>({
    source: () => ({ failed: !!res.error(), data: res.error() ? undefined : res.value() }),
    computation: (now, previous) => (now.failed ? undefined : (now.data ?? previous?.value)),
  });
  return {
    value,
    loading: res.isLoading,
    error: computed(() => (res.error() ? errorMessage(res.error()) : '')),
    reload: () => res.reload(),
  };
}

export type Query<T> = ReturnType<typeof query<unknown, T>>;
