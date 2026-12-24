namespace Cuadra.Domain;

public enum Role { Admin, Analyst, Auditor }

public enum ChannelType { Gateway, Bank, Wallet }

public enum OrderStatus { Matched, Review, Unmatched, NoMoney, Duplicate, MissedWebhook, Approved, Rejected }

/// <summary>Every row of these types belongs to one merchant; PostgreSQL row level security enforces it.</summary>
public interface ITenantOwned
{
    int MerchantId { get; set; }
}

public class Merchant
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class User : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public Role Role { get; set; }
}

public class Channel : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public required string Name { get; set; }
    public ChannelType Type { get; set; }
}

public class Order : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int Number { get; set; }
    public required string Customer { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public int ChannelId { get; set; }
    public Channel? Channel { get; set; }

    /// <summary>False when the gateway took the money but never told us.</summary>
    public bool Confirmed { get; set; } = true;

    public OrderStatus Status { get; set; } = OrderStatus.NoMoney;
    public double? Score { get; set; }
    public bool? HumanApproved { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }

    public List<Allocation> Allocations { get; set; } = [];
    public List<Note> Notes { get; set; } = [];
    public List<Proposal> Proposals { get; set; } = [];
}

/// <summary>A movement reported by a bank, gateway or wallet.</summary>
public class BankLine : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int ChannelId { get; set; }
    public Channel? Channel { get; set; }
    public DateOnly Date { get; set; }
    public required string Description { get; set; }
    public decimal Amount { get; set; }
    public int? Reference { get; set; }
    public required string Fingerprint { get; set; }
    public List<Allocation> Allocations { get; set; } = [];
}

/// <summary>Links money to orders. One line can pay many orders (batch deposit).</summary>
public class Allocation : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public int BankLineId { get; set; }
    public BankLine? BankLine { get; set; }
    public decimal Amount { get; set; }
}

public class Note : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int OrderId { get; set; }
    public required string Author { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset At { get; set; }
}

public class Proposal : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public required string Recommendation { get; set; }
    public required string Explanation { get; set; }
    public double Confidence { get; set; }
    public required string Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal CostUsd { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ImportBatch : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public int ChannelId { get; set; }
    public Channel? Channel { get; set; }
    public required string FileName { get; set; }
    public required string FileHash { get; set; }
    public int Lines { get; set; }
    public int Matched { get; set; }
    public int Invalid { get; set; }
    public DateTimeOffset At { get; set; }
}

public class MatchingRules : ITenantOwned
{
    public int Id { get; set; }
    public int MerchantId { get; set; }
    public double Auto { get; set; } = 0.95;
    public double Agent { get; set; } = 0.70;
    public decimal Tolerance { get; set; } = 1.50m;
    public int Days { get; set; } = 3;
}

public class AuditEntry : ITenantOwned
{
    public long Id { get; set; }
    public int MerchantId { get; set; }
    public DateTimeOffset At { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
}
