using System.Globalization;
using System.Text;
using Cuadra.Domain;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Application;

public class OrderService(ICuadraDb db, ICurrentUser user, TimeProvider clock)
{
    private static readonly OrderStatus[] MatchedSet = [OrderStatus.Matched, OrderStatus.Approved];
    private static readonly OrderStatus[] ProblemSet =
        [OrderStatus.Unmatched, OrderStatus.NoMoney, OrderStatus.Duplicate, OrderStatus.Rejected];
    private static readonly OrderStatus[] ReviewSet = [OrderStatus.Review, OrderStatus.MissedWebhook];
    private static readonly OrderStatus[] PendingSet =
        [OrderStatus.Review, OrderStatus.MissedWebhook, OrderStatus.Unmatched, OrderStatus.NoMoney, OrderStatus.Duplicate];

    public async Task<Page<OrderDto>> ListAsync(string? channel, string? filter, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(channel)) query = query.Where(o => o.Channel!.Name == channel);

        var statuses = filter switch
        {
            "matched" => MatchedSet, "review" => ReviewSet, "problems" => ProblemSet, "pending" => PendingSet, _ => null
        };
        if (statuses is not null) query = query.Where(o => statuses.Contains(o.Status));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            var number = int.TryParse(term.TrimStart('#'), out var n) ? n : -1;
            query = query.Where(o => o.Number == number || o.Customer.ToLower().Contains(term)
                || o.Allocations.Any(a => a.BankLine!.Description.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var size = Math.Clamp(pageSize, 1, 100);
        var items = await query.OrderByDescending(o => o.Number)
            .Skip((Math.Clamp(page, 1, 100_000) - 1) * size).Take(size)
            .WithMoney().ToListAsync(ct);

        return new(items.Select(o => OrderDto.From(o, clock.Today())).ToList(), total);
    }

    public async Task<OrderDetail> GetAsync(int id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().WithMoney().Include(o => o.Notes).Include(o => o.Proposals)
            .FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw AppException.NotFound("la orden");
        var rules = await db.Rules.AsNoTracking().SingleAsync(ct);
        var first = order.Allocations.OrderBy(a => a.BankLine!.Date).FirstOrDefault();
        var signals = first is null ? [] : Matching.Score(order, first.BankLine!, first.Amount, rules).Signals;
        var proposal = order.Proposals.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

        return new(OrderDto.From(order, clock.Today()), signals, proposal is null ? null : ProposalDto.From(proposal),
            order.Notes.OrderBy(n => n.At).Select(n => new NoteDto(n.Author, n.Text, n.At)).ToList());
    }

    public async Task<OrderDto> CreateAsync(string? customer, decimal amount, string? channel, CancellationToken ct)
    {
        customer = customer?.Trim();
        if (string.IsNullOrEmpty(customer) || customer.Length > 100) throw AppException.Invalid("Escribe el nombre del cliente (máximo 100).");
        if (amount is <= 0 or > 1_000_000) throw AppException.Invalid("El monto debe estar entre 0.01 y 1,000,000.");
        var target = await db.Channels.FirstOrDefaultAsync(c => c.Name == channel, ct) ?? throw AppException.Invalid("Canal desconocido.");

        var order = new Order
        {
            Customer = customer, Amount = decimal.Round(amount, 2), Date = clock.Today(), Channel = target,
            Number = (await db.Orders.MaxAsync(o => (int?)o.Number, ct) ?? 100) + 1
        };
        db.Orders.Add(order);
        db.Log(clock, user.Name, $"Creó la orden #{order.Number}");
        await db.SaveChangesAsync(ct);
        return OrderDto.From(order, clock.Today());
    }

    public async Task<OrderDto> DecideAsync(int id, bool approve, string? reason, CancellationToken ct)
    {
        var order = await db.Orders.WithMoney().FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw AppException.NotFound("la orden");
        if (order.HumanApproved is not null) throw AppException.Conflict("Esta orden ya fue decidida.");

        var received = order.Allocations.Sum(a => a.Amount);
        if (approve && received == 0) throw AppException.Conflict("No se puede aprobar una orden sin dinero.");
        reason = reason?.Trim();
        if ((!approve || received != order.Amount) && string.IsNullOrEmpty(reason))
            throw AppException.Invalid("Indica el motivo: hay un rechazo o una diferencia de monto.");
        if (reason?.Length > 300) throw AppException.Invalid("El motivo admite 300 caracteres.");

        order.HumanApproved = approve;
        order.DecisionReason = reason;
        order.DecidedAt = clock.GetUtcNow();
        Matching.Evaluate(order, await db.Rules.SingleAsync(ct));
        db.Log(clock, user.Name, $"{(approve ? "Aprobó" : "Rechazó")} la orden #{order.Number}"
            + (string.IsNullOrEmpty(reason) ? "" : $": {reason}"));
        await db.SaveChangesAsync(ct);
        return OrderDto.From(order, clock.Today());
    }

    public async Task AddNoteAsync(int id, string? text, CancellationToken ct)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 500) throw AppException.Invalid("El comentario va de 1 a 500 caracteres.");
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw AppException.NotFound("la orden");
        db.Notes.Add(new Note { OrderId = order.Id, Author = user.Name, Text = text, At = clock.GetUtcNow() });
        db.Log(clock, user.Name, $"Comentó la orden #{order.Number}");
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> ExportCsvAsync(CancellationToken ct)
    {
        var orders = await db.Orders.AsNoTracking().Include(o => o.Channel).OrderBy(o => o.Number).ToListAsync(ct);
        var csv = new StringBuilder("orden,fecha,cliente,monto,canal,estado\n");
        foreach (var o in orders)
            csv.AppendLine(string.Join(',', Cell(o.Number.ToString()), Cell(o.Date.ToString("yyyy-MM-dd")), Cell(o.Customer),
                Cell(o.Amount.ToString("0.00", CultureInfo.InvariantCulture)), Cell(o.Channel!.Name), Cell(o.Status.ToString())));
        return csv.ToString();
    }

    /// <summary>Quotes a value and defuses spreadsheet formulas.</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
