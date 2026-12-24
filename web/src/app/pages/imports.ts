import { Component, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { dateTime, day, download, errorMessage, money, sampleCsv } from '../core/logic';
import { Line } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { MatchDialog } from '../dialogs/match-dialog';
import { State } from '../shared/state';

@Component({
  selector: 'app-imports',
  imports: [MatchDialog, State],
  template: `<h2>Importar estado de cuenta</h2>
    <div class="stack">
      <section class="box"><h3>Subir CSV</h3>
        <p class="gr">Columnas: fecha (aaaa-mm-dd), descripcion, monto. Se cruza contra las órdenes pendientes.</p>
        <form class="acc" (submit)="$event.preventDefault(); upload(channel.value, file)">
          <select #channel required aria-label="Canal del archivo">
            <option value="">Elige el canal</option>
            @for (c of ui.channels.value(); track c.name) { <option [value]="c.name">{{ c.name }}</option> }
          </select>
          <input #file type="file" accept=".csv" required aria-label="Archivo CSV" />
          <button class="primary" [disabled]="ui.busy()">Importar</button>
          <button type="button" (click)="sample(channel.value)">Descargar CSV de ejemplo</button>
        </form>
      </section>

      <section class="box"><h3>Ingresos sin orden</h3>
        <app-state [query]="lines" />
        @if (lines.value(); as list) {
          @if (list.length) {
            <div class="scroll"><table>
              <tr><th>Fecha</th><th>Descripción</th><th>Canal</th><th class="n">Monto</th><th></th></tr>
              @for (l of list; track l.id) {
                <tr><td>{{ day(l.date) }}</td><td>{{ l.description }}</td><td>{{ l.channel }}</td><td class="n">{{ money(l.amount) }}</td>
                  <td class="n"><button type="button" (click)="matching.set(l)">Cruzar</button></td></tr>
              }
            </table></div>
          } @else { <p class="gr">No hay ingresos sin orden.</p> }
        }
      </section>

      <section class="box"><h3>Historial</h3>
        <app-state [query]="history" />
        @if (history.value(); as list) {
          @if (list.length) {
            <div class="scroll"><table>
              <tr><th>Fecha</th><th>Canal</th><th>Archivo</th><th class="n">Líneas</th><th class="n">Cruzadas</th><th class="n">Inválidas</th></tr>
              @for (h of list; track $index) {
                <tr><td>{{ dateTime(h.at) }}</td><td>{{ h.channel }}</td><td>{{ h.fileName }}</td><td class="n">{{ h.lines }}</td><td class="n">{{ h.matched }}</td><td class="n">{{ h.invalid }}</td></tr>
              }
            </table></div>
          } @else { <p class="gr">Todavía no se importó ningún archivo.</p> }
        }
      </section>
    </div>
    @if (matching(); as line) { <app-match-dialog [line]="line" (closed)="matching.set(null)" /> }`,
})
export class Imports {
  protected readonly ui = inject(Ui);
  private readonly api = inject(Api);
  protected readonly lines = query(() => true, () => this.api.unmatchedLines());
  protected readonly history = query(() => true, () => this.api.imports());
  protected readonly matching = signal<Line | null>(null);
  protected readonly money = money;
  protected readonly day = day;
  protected readonly dateTime = dateTime;

  protected upload(channel: string, input: HTMLInputElement) {
    const file = input.files?.[0];
    if (!channel || !file) return this.ui.notify('Elige el canal y el archivo.');
    this.ui.run(
      this.api.importCsv(file, channel),
      (r) => `${r.matched} cruzadas, ${r.unmatched} sin orden, ${r.invalid} líneas inválidas`,
      () => (input.value = ''),
    );
  }

  protected sample(channel: string) {
    this.api.orders({ filter: 'pending', channel, pageSize: 100 }).subscribe({
      next: ({ items }) => {
        const waiting = items.filter((o) => o.received === null).slice(0, 2);
        const today = new Date().toLocaleDateString('sv');
        download(new Blob([sampleCsv(waiting, today)], { type: 'text/csv' }), 'ejemplo.csv');
      },
      error: (e) => this.ui.notify(errorMessage(e)),
    });
  }
}
