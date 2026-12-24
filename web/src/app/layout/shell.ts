import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { ROLE_LABEL, STATUS, initials } from '../core/logic';
import { Role } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { NewOrderDialog } from '../dialogs/new-order-dialog';
import { OrderDialog } from '../dialogs/order-dialog';
import { Icon, IconName } from '../shared/icon';
import { Logo } from '../shared/logo';

const MENU: { path: string; label: string; icon: IconName; roles?: Role[] }[] = [
  { path: '/inicio', label: 'Inicio', icon: 'home' },
  { path: '/transacciones', label: 'Transacciones', icon: 'list' },
  { path: '/excepciones', label: 'Excepciones', icon: 'alert' },
  { path: '/importar', label: 'Importar', icon: 'upload', roles: ['Admin', 'Analyst'] },
  { path: '/metricas', label: 'Métricas', icon: 'chart' },
  { path: '/reglas', label: 'Reglas', icon: 'sliders', roles: ['Admin'] },
  { path: '/usuarios', label: 'Usuarios', icon: 'users', roles: ['Admin'] },
  { path: '/auditoria', label: 'Auditoría', icon: 'clock', roles: ['Admin', 'Auditor'] },
];

const PHONE = '(max-width: 700px)';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, Logo, OrderDialog, NewOrderDialog],
  templateUrl: './shell.html',
  styleUrl: './shell.css',
})
export class Shell {
  protected readonly ui = inject(Ui);
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly menuOpen = signal(!matchMedia(PHONE).matches);
  protected readonly bellOpen = signal(false);
  protected readonly notices = query(() => true, () => this.api.orders({ filter: 'pending', pageSize: 5 }));
  protected readonly menu = computed(() => {
    const role = this.auth.session()!.role;
    return MENU.filter((m) => !m.roles || m.roles.includes(role));
  });
  protected readonly topChannels = computed(() =>
    [...(this.ui.channels.value() ?? [])].sort((a, b) => b.pending - a.pending).slice(0, 4),
  );
  protected readonly STATUS = STATUS;
  protected readonly ROLE_LABEL = ROLE_LABEL;
  protected readonly initials = initials;

  /** On phones the menu covers the page, so picking an entry closes it. */
  protected closeOnPhone(event: Event) {
    if (matchMedia(PHONE).matches && (event.target as Element).closest('a, button')) this.menuOpen.set(false);
  }

  protected search(term: string) {
    this.ui.search.set(term);
    if (!/^\/(inicio|excepciones|transacciones)/.test(this.router.url)) void this.router.navigateByUrl('/transacciones');
  }

  protected showChannel(name: string) {
    this.ui.channel.set(name);
    void this.router.navigateByUrl('/transacciones');
  }

  protected openNotice(id: number) {
    this.bellOpen.set(false);
    this.ui.orderId.set(id);
  }
}
