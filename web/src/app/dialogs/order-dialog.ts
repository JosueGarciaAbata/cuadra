import { Component, computed, inject, input, signal } from '@angular/core';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { STATUS, canApprove, dateTime, day, errorMessage, initials, isPending, money, needsReason } from '../core/logic';
import { AgentProposal, Order } from '../core/models';
import { query } from '../core/query';
import { Ui } from '../core/ui';
import { Modal } from '../shared/modal';
import { State } from '../shared/state';

const RECOMMENDATION = { approve: 'Aprobar', reject: 'Rechazar', investigate: 'Investigar' };

@Component({
  selector: 'app-order-dialog',
  imports: [Modal, State],
  template: `<app-modal (closed)="ui.orderId.set(null)">
    <app-state [query]="detail" />
    @if (detail.value(); as d) {
      @let o = d.order;
      @let status = STATUS[o.status];
      <h3>Orden #{{ o.number }}, {{ o.customer }} <span class="tag {{ status.css }}">{{ status.label }}</span></h3>
      <p class="gr">
        {{ money(o.amount) }} por {{ o.channel }}, {{ day(o.date) }}.
        {{ o.received === null ? 'Sin dinero recibido.' : 'Entró ' + money(o.received) + (o.payer ? ' de ' + o.payer : '') + '.' }}
      </p>
      @if (d.signals.length) {
        <div class="scroll">
          <table>
            <tr><th>Señal</th><th>Detalle</th><th>Puntos</th></tr>
            @for (s of d.signals; track $index) {
              <tr><td>{{ s.name }}</td><td>{{ s.detail }}</td><td>{{ s.points.toFixed(2) }}</td></tr>
            }
            @if (o.score !== null) { <tr><td><b>Total</b></td><td></td><td><b>{{ o.score.toFixed(2) }}</b></td></tr> }
          </table>
        </div>
      }

      @if (proposal() ?? d.proposal; as p) {
        <p><b>El agente sugiere: {{ RECOMMENDATION[p.recommendation] }}</b> ({{ (p.confidence * 100).toFixed(0) }}% de confianza)<br />
          {{ p.explanation }}<br /><small class="gr">{{ p.model }}, {{ dateTime(p.createdAt) }}. Solo propone: la decisión es tuya.</small></p>
      } @else {
        <p>{{ status.hint }}</p>
      }
      @if (auth.canEdit() && isPending(o)) {
        <div class="acc">
          <button type="button" [disabled]="analyzing()" (click)="analyze()">{{ analyzing() ? 'Analizando…' : 'Analizar con agente' }}</button>
          @if (agentError()) { <span class="error" role="alert">{{ agentError() }}</span> }
        </div>
      }

      @for (n of d.notes; track $index) {
        <div class="item"><span class="av">{{ initials(n.author) }}</span>
          <div><b>{{ n.author }}</b>&ngsp;<span class="gr">{{ dateTime(n.at) }}</span><div>{{ n.text }}</div></div>
        </div>
      }

      @if (auth.canEdit()) {
        <form class="acc" (submit)="$event.preventDefault(); comment(o, note)">
          <input #note placeholder="Agregar comentario" aria-label="Comentario" />
          <button [disabled]="ui.busy()">Comentar</button>
        </form>
        @if (isPending(o)) {
          <div class="acc">
            <input #reason placeholder="Motivo de la decisión" aria-label="Motivo de la decisión" (input)="reasonError.set('')" />
            @if (canApprove(o)) {
              <button type="button" class="primary" [disabled]="ui.busy()" (click)="decide(o, true, reason.value)">Aprobar</button>
            }
            <button type="button" [disabled]="ui.busy()" (click)="decide(o, false, reason.value)">Rechazar</button>
            @if (reasonError()) { <span class="error" role="alert">{{ reasonError() }}</span> }
          </div>
        }
      }
    }
    @if (ui.toast()) { <p role="status"><b>{{ ui.toast() }}</b></p> }
    <div class="acc"><button type="button" (click)="ui.orderId.set(null)">Cerrar</button></div>
  </app-modal>`,
  styles: 'form input, .acc input { flex: 1; min-width: 180px; }',
})
export class OrderDialog {
  readonly id = input.required<number>();
  protected readonly ui = inject(Ui);
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  protected readonly detail = query(() => this.id(), (id) => this.api.order(id));
  protected readonly analyzing = signal(false);
  protected readonly agentError = signal('');
  protected readonly proposal = signal<AgentProposal | null>(null);
  protected readonly reasonError = signal('');
  protected readonly STATUS = STATUS;
  protected readonly RECOMMENDATION = RECOMMENDATION;
  protected readonly money = money;
  protected readonly day = day;
  protected readonly dateTime = dateTime;
  protected readonly initials = initials;
  protected readonly isPending = isPending;
  protected readonly canApprove = canApprove;

  protected analyze() {
    this.analyzing.set(true);
    this.agentError.set('');
    this.api.analyze(this.id()).subscribe({
      next: (p) => {
        this.proposal.set(p);
        this.analyzing.set(false);
      },
      error: (e) => {
        this.agentError.set(errorMessage(e));
        this.analyzing.set(false);
      },
    });
  }

  protected comment(order: Order, input: HTMLInputElement) {
    const text = input.value.trim();
    if (text) this.ui.run(this.api.addNote(order.id, text), 'Comentario guardado', () => (input.value = ''));
  }

  protected decide(order: Order, approve: boolean, raw: string) {
    const reason = raw.trim() || null;
    if (!reason && needsReason(order, approve)) return this.reasonError.set('Escribe el motivo.');
    this.ui.run(
      this.api.decide(order.id, approve, reason),
      `Orden #${order.number}: ${approve ? 'aprobado' : 'rechazado'}`,
      () => this.ui.orderId.set(null),
    );
  }
}
