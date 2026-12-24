import { Component, inject } from '@angular/core';
import { Api } from '../core/api';
import { ROLE_LABEL, initials } from '../core/logic';
import { query } from '../core/query';
import { State } from '../shared/state';

@Component({
  selector: 'app-users',
  imports: [State],
  template: `<h2>Usuarios y roles</h2>
    <div class="cols">
      <section class="box"><h3>Equipo</h3>
        <app-state [query]="users" />
        @for (u of users.value(); track u.email) {
          <div class="item"><span class="av">{{ initials(u.name) }}</span>
            <div><b>{{ u.name }}</b><div class="gr">{{ ROLE_LABEL[u.role] }}, {{ u.email }}</div></div></div>
        }
      </section>
      <section class="box"><h3>Permisos</h3>
        <table>
          <tr><th>Acción</th><th>Analista</th><th>Admin</th><th>Auditor</th></tr>
          <tr><td>Ver órdenes</td><td>Sí</td><td>Sí</td><td>Sí</td></tr>
          <tr><td>Importar y aprobar</td><td>Sí</td><td>Sí</td><td>No</td></tr>
          <tr><td>Reglas y usuarios</td><td>No</td><td>Sí</td><td>No</td></tr>
          <tr><td>Auditoría</td><td>No</td><td>Sí</td><td>Sí</td></tr>
        </table>
      </section>
    </div>`,
})
export class Users {
  private readonly api = inject(Api);
  protected readonly users = query(() => true, () => this.api.users());
  protected readonly ROLE_LABEL = ROLE_LABEL;
  protected readonly initials = initials;
}
