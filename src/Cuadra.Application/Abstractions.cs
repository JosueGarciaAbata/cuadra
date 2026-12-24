using Cuadra.Domain;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Application;

/// <summary>Persistence port. Every query is already limited to the current merchant by the database.</summary>
public interface ICuadraDb
{
    DbSet<Merchant> Merchants { get; }
    DbSet<User> Users { get; }
    DbSet<Channel> Channels { get; }
    DbSet<Order> Orders { get; }
    DbSet<BankLine> BankLines { get; }
    DbSet<Allocation> Allocations { get; }
    DbSet<Note> Notes { get; }
    DbSet<Proposal> Proposals { get; }
    DbSet<ImportBatch> ImportBatches { get; }
    DbSet<MatchingRules> Rules { get; }
    DbSet<AuditEntry> Audit { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface ICurrentUser
{
    int MerchantId { get; }
    string Name { get; }
}

public record ModelAnswer(string Recommendation, string Explanation, double Confidence, int InputTokens, int OutputTokens);

/// <summary>A read-only function the agent may call while reasoning.</summary>
public record AgentTool(string Name, string Description, Delegate Function);

public interface IAgentModel
{
    bool IsConfigured { get; }
    string Name { get; }
    decimal Cost(int inputTokens, int outputTokens);
    Task<ModelAnswer> AskAsync(string instructions, string data, IReadOnlyList<AgentTool> tools, CancellationToken ct);
}

public class AppException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static AppException NotFound(string what) => new(404, $"No existe {what}.");
    public static AppException Invalid(string message) => new(400, message);
    public static AppException Conflict(string message) => new(409, message);
}

public static class DbExtensions
{
    public static void Log(this ICuadraDb db, TimeProvider clock, string actor, string action) =>
        db.Audit.Add(new AuditEntry { At = clock.GetUtcNow(), Actor = actor, Action = action });

    public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>Calendar day of an instant in the business time zone (TZ variable).</summary>
    public static DateOnly LocalDay(this DateTimeOffset at) => DateOnly.FromDateTime(at.ToLocalTime().DateTime);

    public static IQueryable<Order> WithMoney(this IQueryable<Order> orders) =>
        orders.Include(o => o.Channel).Include(o => o.Allocations).ThenInclude(a => a.BankLine);
}
