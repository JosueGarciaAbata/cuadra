import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { errorMessage } from '../core/logic';
import { Logo } from '../shared/logo';

@Component({
  selector: 'app-login',
  imports: [Logo],
  template: `<main>
    <form (submit)="$event.preventDefault(); login(email.value, password.value)">
      <app-logo />
      <h1>Entrar</h1>
      <p class="gr">Cada pago, explicado.</p>
      <label>Correo<input #email type="email" required autocomplete="username" /></label>
      <label>Contraseña<input #password type="password" required autocomplete="current-password" /></label>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      <button class="primary" [disabled]="busy()">{{ busy() ? 'Entrando…' : 'Entrar' }}</button>
    </form>
  </main>`,
  styles: `
    main { min-height: 100vh; display: grid; place-items: center; padding: 16px;
      background: radial-gradient(70% 130% at 55% 0, #3a52e0 0, #3a52e055 30%, transparent 68%), linear-gradient(#212743, #10142a); }
    form { width: min(380px, 100%); display: grid; gap: 12px; background: #fff; border-radius: 16px; padding: 32px; }
    h1 { margin: 8px 0 0; font-size: 26px; }
    p { margin: 0; }
    label { display: grid; gap: 4px; font-weight: 500; }
    button { padding: 10px; }
  `,
})
export class Login {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected login(email: string, password: string) {
    if (!email || !password) return this.error.set('Escribe tu correo y contraseña.');
    this.busy.set(true);
    this.error.set('');
    this.api.login(email.trim(), password).subscribe({
      next: (session) => {
        this.auth.start(session);
        void this.router.navigateByUrl('/inicio');
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
