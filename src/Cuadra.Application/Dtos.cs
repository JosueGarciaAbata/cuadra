using Cuadra.Domain;

namespace Cuadra.Application;

public record OrderDto(
    int Id, int Number, string Customer, decimal Amount, DateOnly Date, string Channel, OrderStatus Status,
    string? Payer, decimal? Received, double? Score, int AgeDays)
{
    public static OrderDto From(Order o, DateOnly today)
    {
        var first = o.Allocations.OrderBy(a => a.BankLine!.Date).FirstOrDefault();
        return new(o.Id, o.Number, o.Customer, o.Amount, o.Date, o.Channel!.Name, o.Status,
            first?.BankLine!.Description, first is null ? null : o.Allocations.Sum(a => a.Amount), o.Score,
            Math.Max(0, today.DayNumber - o.Date.DayNumber));
    }
}

public record Page<T>(IReadOnlyList<T> Items, int Total);
public record ProposalDto(string Recommendation, string Explanation, double Confidence, string Model, DateTimeOffset CreatedAt)
{
    public static ProposalDto From(Proposal p) => new(p.Recommendation, p.Explanation, p.Confidence, p.Model, p.CreatedAt);
}
public record NoteDto(string Author, string Text, DateTimeOffset At);
public record OrderDetail(OrderDto Order, IReadOnlyList<Signal> Signals, ProposalDto? Proposal, IReadOnlyList<NoteDto> Notes);
public record LineDto(int Id, DateOnly Date, string Description, decimal Amount, string Channel);
public record ImportResult(int Matched, int Unmatched, int Invalid);
public record ImportDto(DateTimeOffset At, string Channel, string FileName, int Lines, int Matched, int Invalid);
public record RulesDto(double Auto, double Agent, decimal Tolerance, int Days);
public record ChannelDto(string Name, ChannelType Type, int Orders, int Pending);
public record AuditDto(DateTimeOffset At, string Actor, string Action);

public record Kpis(int MatchedPct, int MatchedAuto, int MatchedHuman, decimal Received, decimal Unexplained, int Pending, int OldestDays);
public record Daily(DateOnly Date, decimal Amount);
public record Reconciliation(decimal Sold, decimal Missing, decimal Shortfall, decimal Duplicates, decimal Unknown, decimal Received);
public record Attention(OrderDto Order, string Suggestion);
public record ChannelRate(string Name, int Matched, int Total);
public record Dashboard(string Merchant, string Period, Kpis Kpis, IReadOnlyList<Daily> Daily, Reconciliation Reconciliation,
    IReadOnlyList<Attention> Attention, IReadOnlyList<ChannelRate> Channels, IReadOnlyList<AuditDto> Activity);

public record Weekly(string Label, int MatchedPct);
public record Cause(OrderStatus Status, int Count);
public record Outcomes(int Matched, int Review, int Problems);
public record TypeAmount(ChannelType Type, decimal Amount);
public record Bucket(string Label, int Count);
public record Approval(string Label, int Pct);
public record CostDay(DateOnly Date, decimal Cost);
public record AgentStats(IReadOnlyList<Approval> ApprovalWeekly, IReadOnlyList<CostDay> CostDaily, decimal MonthCost, int Calls);
public record Metrics(IReadOnlyList<Weekly> Weekly, IReadOnlyList<Cause> Causes, Outcomes Outcomes,
    IReadOnlyList<TypeAmount> ByType, IReadOnlyList<Bucket> Aging, AgentStats Agent);
