import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Role, Session } from './models';

const KEY = 'cuadra.session';

@Injectable({ providedIn: 'root' })
export class Auth {
  readonly session = signal<Session | null>(JSON.parse(sessionStorage.getItem(KEY) ?? 'null'));
  readonly canEdit = computed(() => ['Admin', 'Analyst'].includes(this.session()?.role ?? ''));

  start(session: Session) {
    sessionStorage.setItem(KEY, JSON.stringify(session));
    this.session.set(session);
  }

  /** Full reload so no data from the previous user stays in memory. */
  logout() {
    sessionStorage.removeItem(KEY);
    location.assign('/login');
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(Auth);
  const token = auth.session()?.token;
  if (!token || !req.url.startsWith('/api/')) return next(req);
  return next(req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401) auth.logout();
      return throwError(() => error);
    }),
  );
};

export const authGuard: CanActivateFn = () =>
  inject(Auth).session() ? true : inject(Router).parseUrl('/login');

export const roleGuard = (...roles: Role[]): CanActivateFn => () => {
  const role = inject(Auth).session()?.role;
  return role && roles.includes(role) ? true : inject(Router).parseUrl('/inicio');
};
