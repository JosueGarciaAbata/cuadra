using System.Globalization;

namespace Cuadra.Domain;

public record Signal(string Name, string Detail, double Points);

public record Scored(double Score, IReadOnlyList<Signal> Signals);

public static class Matching
{
    public static Scored Score(Order order, BankLine line, decimal paid, MatchingRules rules)
    {
        var difference = order.Amount - paid;
        var amount = difference == 0 ? 1 : difference > 0 && difference <= rules.Tolerance ? 0.8 : 0;
        var days = Math.Abs(line.Date.DayNumber - order.Date.DayNumber);
        var date = days <= rules.Days ? Math.Max(0, 1 - days / 10.0) : 0;
        var customer = Text.Normalize(order.Customer);
        var payer = Text.Normalize(line.Description);
        var name = Text.JaroWinkler(customer, payer);
        var reference = line.Reference == order.Number;

        var total = reference && difference == 0 ? 1 : 0.45 * amount + 0.35 * name + 0.20 * date;
        var money = Math.Abs(difference).ToString("0.00", CultureInfo.InvariantCulture);

        return new Scored(Math.Round(total, 4),
        [
            new("Referencia", reference ? $"Orden #{order.Number}" : "No viene", reference ? 1 : 0),
            new("Monto", difference == 0 ? "Igual" : $"{(difference > 0 ? "Faltan" : "Sobran")} ${money}", amount),
            new("Fecha", $"{days} días de diferencia", Math.Round(date, 2)),
            new("Nombre", $"{payer} contra {customer}", Math.Round(name, 2))
        ]);
    }

    /// <summary>Recomputes score and status. Allocations must have their BankLine loaded.</summary>
    public static void Evaluate(Order order, MatchingRules rules)
    {
        var received = order.Allocations.Sum(a => a.Amount);
        var first = order.Allocations.OrderBy(a => a.BankLine!.Date).FirstOrDefault();
        order.Score = first is null ? null : Score(order, first.BankLine!, Math.Min(received, first.Amount), rules).Score;

        // A human decision always wins over the rules.
        if (order.HumanApproved is { } approved)
            order.Status = approved ? OrderStatus.Approved : OrderStatus.Rejected;
        else if (first is null)
            order.Status = OrderStatus.NoMoney;
        else if (order.Allocations.Count > 1 && received >= order.Amount * 2)
            order.Status = OrderStatus.Duplicate;
        else if (!order.Confirmed)
            order.Status = OrderStatus.MissedWebhook;
        else
            order.Status = order.Score >= rules.Auto ? OrderStatus.Matched
                : order.Score >= rules.Agent ? OrderStatus.Review
                : OrderStatus.Unmatched;
    }

    public static bool IsPending(OrderStatus status) =>
        status is not (OrderStatus.Matched or OrderStatus.Approved or OrderStatus.Rejected);
}
