import { Order, Role, Status } from './models';

export const STATUS: Record<Status, { label: string; css: 'ok' | 'rev' | 'mal'; hint: string }> = {
  Matched: { label: 'Cuadra solo', css: 'ok', hint: 'Sin observaciones.' },
  Approved: { label: 'Aprobado', css: 'ok', hint: 'Aprobado por una persona.' },
  Review: { label: 'Por revisar', css: 'rev', hint: 'Las reglas no alcanzan el umbral. Revisa las señales antes de decidir.' },
  MissedWebhook: { label: 'Webhook perdido', css: 'rev', hint: 'El dinero entró pero la orden sigue pendiente porque el webhook no llegó.' },
  Unmatched: { label: 'Sin cruce', css: 'mal', hint: 'Ningún movimiento coincide lo suficiente con esta orden.' },
  NoMoney: { label: 'Sin dinero', css: 'mal', hint: 'No hay ningún ingreso para esta orden. Confirma con el cliente antes de entregar.' },
  Duplicate: { label: 'Cobro duplicado', css: 'mal', hint: 'Hay más de un cobro para una sola orden.' },
  Rejected: { label: 'Rechazado', css: 'mal', hint: 'Rechazado por una persona.' },
};

export const ROLE_LABEL: Record<Role, string> = { Admin: 'Admin del comercio', Analyst: 'Analista', Auditor: 'Auditor' };

export const isPending = (o: Order) => !['Matched', 'Approved', 'Rejected'].includes(o.status);
export const canApprove = (o: Order) => isPending(o) && o.received !== null;
/** A reason is mandatory when rejecting, or when the amounts differ. */
export const needsReason = (o: Order, approve: boolean) =>
  !approve || (o.received !== null && Math.round(o.received * 100) !== Math.round(o.amount * 100));

export const money = (n: number, decimals = 2) =>
  (n < 0 ? '-$' : '$') +
  Math.abs(n).toLocaleString('en-US', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });

/** `yyyy-MM-dd` to `dd/MM`, without going through Date (no time zone shifts). */
export const day = (date: string) => `${date.slice(8, 10)}/${date.slice(5, 7)}`;

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString('es', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', hour12: false });

const MONTHS = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'];
export const periodLabel = (period: string) => `${MONTHS[+period.slice(5, 7) - 1]} ${period.slice(0, 4)}`;

export const initials = (name: string) => name.split(' ').map((p) => p[0]).slice(0, 2).join('').toUpperCase();

/** Sample bank statement: one line per order still waiting for money, plus one unknown deposit. */
export function sampleCsv(waiting: Order[], today: string): string {
  // Commas, quotes and leading formula characters are dropped from names.
  const clean = (s: string) => s.replace(/[",\r\n]+/g, ' ').replace(/^[=+\-@\s]+/, '').toUpperCase();
  return [
    'fecha,descripcion,monto',
    ...waiting.map((o) => `${o.date},${clean(o.customer)},${o.amount.toFixed(2)}`),
    `${today},DEPOSITO EN VENTANILLA,75.00`,
  ].join('\n');
}

export function download(content: Blob, fileName: string) {
  const a = document.createElement('a');
  a.href = URL.createObjectURL(content);
  a.download = fileName;
  a.click();
  URL.revokeObjectURL(a.href);
}

/** Message from the API (`{error}`), looking through the wrapper that resources add. */
export function errorMessage(error: unknown): string {
  const e = error as { status?: number; error?: { error?: string }; cause?: unknown } | undefined;
  if (e?.error?.error) return e.error.error;
  if (e?.cause) return errorMessage(e.cause);
  if (e?.status === 0) return 'No hay conexión con el servidor.';
  if (e?.status === 413) return 'El archivo es demasiado grande (máximo 2 MB).';
  return 'Algo salió mal. Intenta de nuevo.';
}
