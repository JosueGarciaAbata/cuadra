using Cuadra.Domain;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Application;

public class ReportService(ICuadraDb db, ICurrentUser user, TimeProvider clock)
{
    public static string Suggestion(OrderStatus status, decimal amount, decimal received) => status switch
    {
        OrderStatus.NoMoney => "No hay ningún ingreso por ese monto. Confirma con el cliente antes de entregar.",
        OrderStatus.Duplicate => "Hay dos cobros y una sola orden. Conviene reembolsar el segundo.",
        OrderStatus.MissedWebhook => "El dinero entró pero la confirmación nunca llegó. Conviene marcarla pagada.",
        OrderStatus.Unmatched => "El pagador o el monto no coinciden. Pide el comprobante.",
        _ when received < amount => $"Faltan ${amount - received:0.00}. Revisa si es comisión del banco.",
        _ => "Las señales no bastan para cuadrar solo. Revisa el detalle."
    };

    // shortcut: reports load one merchant's orders in memory, move to SQL aggregates past ~50k orders.
    private async Task<List<Order>> OrdersAsync(string? channel, CancellationToken ct) =>
        await db.Orders.AsNoTracking().WithMoney()
            .Where(o => channel == null || o.Channel!.Name == channel).ToListAsync(ct);

    private static bool Matched(Order o) => o.Status is OrderStatus.Matched or OrderStatus.Approved;
    private static int Pct(int part, int total) => total == 0 ? 0 : (int)Math.Round(part * 100.0 / total);

    public async Task<List<ChannelDto>> ChannelsAsync(CancellationToken ct)
    {
        var channels = await db.Channels.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);
        var counts = await db.Orders.GroupBy(o => new { o.ChannelId, o.Status })
            .Select(g => new { g.Key.ChannelId, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        return channels.Select(c =>
        {
            var own = counts.Where(x => x.ChannelId == c.Id).ToList();
            return new ChannelDto(c.Name, c.Type, own.Sum(x => x.Count), own.Where(x => Matching.IsPending(x.Status)).Sum(x => x.Count));
        }).ToList();
    }

    public async Task<Dashboard> DashboardAsync(string? channel, CancellationToken ct)
    {
        channel = string.IsNullOrWhiteSpace(channel) ? null : channel;
        var today = clock.Today();
        var orders = await OrdersAsync(channel, ct);
        var lines = await db.BankLines.AsNoTracking().Include(l => l.Allocations)
            .Where(l => channel == null || l.Channel!.Name == channel).ToListAsync(ct);

        var pending = orders.Where(o => Matching.IsPending(o.Status)).ToList();
        var matched = orders.Where(Matched).ToList();
        var received = lines.Sum(l => l.Amount);
        static decimal Paid(Order o) => o.Allocations.Sum(a => a.Amount);

        var reconciliation = new Reconciliation(
            orders.Sum(o => o.Amount),
            orders.Where(o => Paid(o) == 0).Sum(o => o.Amount),
            orders.Where(o => Paid(o) > 0).Sum(o => Math.Max(0, o.Amount - Paid(o))),
            orders.Sum(o => Math.Max(0, Paid(o) - o.Amount)),
            lines.Sum(l => l.Amount - l.Allocations.Sum(a => a.Amount)),
            received);

        var names = await db.Channels.AsNoTracking().OrderBy(c => c.Id).Select(c => c.Name).ToListAsync(ct);
        var activity = await db.Audit.AsNoTracking().OrderByDescending(a => a.At).Take(6)
            .Select(a => new AuditDto(a.At, a.Actor, a.Action)).ToListAsync(ct);

        return new(
            (await db.Merchants.AsNoTracking().SingleAsync(ct)).Name,
            (orders.Count == 0 ? today : orders.Max(o => o.Date)).ToString("yyyy-MM"),
            new(Pct(matched.Count, orders.Count), matched.Count(o => o.HumanApproved != true),
                matched.Count(o => o.HumanApproved == true), received, pending.Sum(o => o.Amount), pending.Count,
                pending.Count == 0 ? 0 : today.DayNumber - pending.Min(o => o.Date.DayNumber)),
            lines.GroupBy(l => l.Date).OrderBy(g => g.Key).Select(g => new Daily(g.Key, g.Sum(l => l.Amount))).ToList(),
            reconciliation,
            pending.OrderByDescending(o => o.Date).ThenByDescending(o => o.Number).Take(8)
                .Select(o => new Attention(OrderDto.From(o, today), Suggestion(o.Status, o.Amount, Paid(o)))).ToList(),
            names.Where(n => channel == null || n == channel)
                .Select(n => new ChannelRate(n, matched.Count(o => o.Channel!.Name == n), orders.Count(o => o.Channel!.Name == n))).ToList(),
            activity);
    }

    public async Task<Metrics> MetricsAsync(CancellationToken ct)
    {
        var today = clock.Today();
        var orders = await OrdersAsync(null, ct);
        var proposals = await db.Proposals.AsNoTracking().Include(p => p.Order).ToListAsync(ct);
        var weeks = Enumerable.Range(0, 4).Reverse()
            .Select(i => (From: today.AddDays(-7 * i - 6), To: today.AddDays(-7 * i))).ToList();
        static string Label((DateOnly From, DateOnly To) w) => $"{w.From:dd/MM} al {w.To:dd/MM}";
        bool In(DateOnly d, (DateOnly From, DateOnly To) w) => d >= w.From && d <= w.To;

        var weekly = weeks.Select(w =>
        {
            var own = orders.Where(o => In(o.Date, w)).ToList();
            return new Weekly(Label(w), Pct(own.Count(Matched), own.Count));
        }).ToList();

        // A proposal counts as accepted when the person decided what the agent recommended.
        var approval = weeks.Select(w =>
        {
            var decided = proposals.Where(p => p.Order!.HumanApproved != null && p.Recommendation != "investigate"
                && In(DateOnly.FromDateTime(p.CreatedAt.UtcDateTime), w)).ToList();
            return new Approval(Label(w), Pct(decided.Count(p => p.Order!.HumanApproved == (p.Recommendation == "approve")), decided.Count));
        }).ToList();

        var cost = Enumerable.Range(0, 7).Reverse().Select(i => today.AddDays(-i))
            .Select(d => new CostDay(d, proposals.Where(p => DateOnly.FromDateTime(p.CreatedAt.UtcDateTime) == d).Sum(p => p.CostUsd))).ToList();

        var pending = orders.Where(o => Matching.IsPending(o.Status)).ToList();
        int Age(Order o) => today.DayNumber - o.Date.DayNumber;

        return new(
            weekly,
            pending.GroupBy(o => o.Status).Select(g => new Cause(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList(),
            new(orders.Count(Matched), pending.Count(o => o.Status is OrderStatus.Review or OrderStatus.MissedWebhook),
                orders.Count(o => o.Status is OrderStatus.Unmatched or OrderStatus.NoMoney or OrderStatus.Duplicate or OrderStatus.Rejected)),
            Enum.GetValues<ChannelType>().Select(t => new TypeAmount(t,
                orders.Where(o => o.Channel!.Type == t).Sum(o => o.Allocations.Sum(a => a.Amount)))).ToList(),
            [
                new("0 a 2 días", pending.Count(o => Age(o) <= 2)),
                new("3 a 7 días", pending.Count(o => Age(o) is >= 3 and <= 7)),
                new("Más de 7 días", pending.Count(o => Age(o) > 7))
            ],
            new(approval, cost, proposals.Sum(p => p.CostUsd), proposals.Count));
    }

    public async Task<RulesDto> RulesAsync(CancellationToken ct)
    {
        var r = await db.Rules.AsNoTracking().SingleAsync(ct);
        return new(r.Auto, r.Agent, r.Tolerance, r.Days);
    }

    public async Task<RulesDto> UpdateRulesAsync(RulesDto input, CancellationToken ct)
    {
        if (input.Agent < 0 || input.Agent > input.Auto || input.Auto > 1 || input.Tolerance is < 0 or > 1000 || input.Days is < 0 or > 30)
            throw AppException.Invalid("Reglas fuera de rango: 0 ≤ agente ≤ auto ≤ 1, tolerancia 0 a 1000, días 0 a 30.");

        var rules = await db.Rules.SingleAsync(ct);
        (rules.Auto, rules.Agent, rules.Tolerance, rules.Days) = (input.Auto, input.Agent, input.Tolerance, input.Days);
        foreach (var order in await db.Orders.Include(o => o.Allocations).ThenInclude(a => a.BankLine).ToListAsync(ct))
            Matching.Evaluate(order, rules);
        db.Log(clock, user.Name, $"Cambió las reglas: auto {input.Auto}, agente {input.Agent}, tolerancia {input.Tolerance}, días {input.Days}");
        await db.SaveChangesAsync(ct);
        return input;
    }
}
