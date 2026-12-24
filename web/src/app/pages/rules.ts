import { Component, inject } from '@angular/core';
import { Api } from '../core/api';
import { Rules } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { State } from '../shared/state';

@Component({
  selector: 'app-rules',
  imports: [State],
  template: `<h2>Reglas de cruce</h2>
    <section class="box">
      <p class="gr">Cada cambio se guarda al salir del campo.</p>
      <app-state [query]="rules" />
      @if (rules.value(); as r) {
        <table>
          <tr><th>Regla</th><th>Valor</th></tr>
          @for (f of fields; track f.key) {
            <tr><td><label [for]="f.key">{{ f.label }}</label></td>
              <td><input [id]="f.key" type="number" min="0" [max]="f.max" [step]="f.step" [value]="r[f.key]" [disabled]="ui.busy()" (change)="save(r, f.key, $any($event.target))" /></td></tr>
          }
        </table>
      }
    </section>`,
})
export class RulesPage {
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly rules = query(() => true, () => this.api.rules());
  protected readonly fields = [
    { key: 'auto', label: 'Cuadrar solo desde este puntaje', step: 0.01, max: 1 },
    { key: 'agent', label: 'Mandar al agente desde este puntaje', step: 0.01, max: 1 },
    { key: 'tolerance', label: 'Faltante aceptado ($)', step: 0.5, max: null },
    { key: 'days', label: 'Días de margen', step: 1, max: null },
  ] as const;

  protected save(rules: Rules, key: keyof Rules, input: HTMLInputElement) {
    const value = input.valueAsNumber;
    if (!input.checkValidity() || Number.isNaN(value)) {
      input.value = String(rules[key]);
      return this.ui.notify('Valor no válido.');
    }
    this.ui.run(this.api.saveRules({ ...rules, [key]: value }), 'Reglas guardadas');
  }
}
