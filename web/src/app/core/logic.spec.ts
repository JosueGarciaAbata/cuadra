import { canApprove, day, errorMessage, needsReason, sampleCsv } from './logic';
import { Order } from './models';

const order: Order = {
  id: 1, number: 101, customer: 'Ana Gómez', amount: 50, date: '2026-12-03', channel: 'Banco A',
  status: 'Review', payer: 'ANA GOMEZ', received: 50, score: 0.8, ageDays: 2,
};

describe('decision rules', () => {
  it('requires a reason to reject or to approve a different amount', () => {
    expect(needsReason(order, true)).toBe(false);
    expect(needsReason(order, false)).toBe(true);
    expect(needsReason({ ...order, received: 49 }, true)).toBe(true);
    expect(needsReason({ ...order, amount: 0.3, received: 0.1 + 0.2 }, true)).toBe(false);
  });

  it('never approves without money or an already closed order', () => {
    expect(canApprove(order)).toBe(true);
    expect(canApprove({ ...order, received: null, status: 'NoMoney' })).toBe(false);
    expect(canApprove({ ...order, status: 'Approved' })).toBe(false);
  });
});

describe('helpers', () => {
  it('formats dates without time zone shifts', () => expect(day('2026-12-03')).toBe('03/12'));

  it('builds a sample CSV that cannot break columns or inject formulas', () => {
    const csv = sampleCsv([{ ...order, customer: '=HYPERLINK("x"),a' }], '2026-12-23');
    expect(csv.split('\n')[1]).toBe('2026-12-03,HYPERLINK( X ) A,50.00');
    expect(csv.split('\n')[2]).toBe('2026-12-23,DEPOSITO EN VENTANILLA,75.00');
  });

  it('reads the API error, also when wrapped by a resource', () => {
    const http = { status: 503, error: { error: 'Sin API key' } };
    expect(errorMessage(http)).toBe('Sin API key');
    expect(errorMessage({ cause: http })).toBe('Sin API key');
    expect(errorMessage({ status: 0 })).toBe('No hay conexión con el servidor.');
  });
});
