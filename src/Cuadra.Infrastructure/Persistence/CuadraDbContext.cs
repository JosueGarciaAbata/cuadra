using System.Text.RegularExpressions;
using Cuadra.Application;
using Cuadra.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cuadra.Infrastructure.Persistence;

public partial class CuadraDbContext(DbContextOptions<CuadraDbContext> options, TenantContext? tenant = null)
    : DbContext(options), ICuadraDb
{
    public DbSet<Merchant> Merchants => Set<Merchant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<BankLine> BankLines => Set<BankLine>();
    public DbSet<Allocation> Allocations => Set<Allocation>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Proposal> Proposals => Set<Proposal>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<MatchingRules> Rules => Set<MatchingRules>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(u => u.Email).IsUnique();
        model.Entity<Channel>().HasIndex(c => new { c.MerchantId, c.Name }).IsUnique();
        model.Entity<Order>().HasIndex(o => new { o.MerchantId, o.Number }).IsUnique();
        model.Entity<Order>().HasIndex(o => new { o.MerchantId, o.Status });
        model.Entity<BankLine>().HasIndex(l => new { l.MerchantId, l.Fingerprint }).IsUnique();
        model.Entity<ImportBatch>().HasIndex(b => new { b.MerchantId, b.FileHash }).IsUnique();
        model.Entity<MatchingRules>().ToTable("matching_rules").HasIndex(r => r.MerchantId).IsUnique();
        model.Entity<AuditEntry>().ToTable("audit_entries").HasIndex(a => new { a.MerchantId, a.At });

        model.Entity<User>().Property(u => u.Role).HasConversion<string>();
        model.Entity<Channel>().Property(c => c.Type).HasConversion<string>();
        model.Entity<Order>().Property(o => o.Status).HasConversion<string>();
        model.Entity<Order>().Property(o => o.Amount).HasPrecision(12, 2);
        model.Entity<BankLine>().Property(l => l.Amount).HasPrecision(12, 2);
        model.Entity<Allocation>().Property(a => a.Amount).HasPrecision(12, 2);
        model.Entity<MatchingRules>().Property(r => r.Tolerance).HasPrecision(12, 2);
        model.Entity<Proposal>().Property(p => p.CostUsd).HasPrecision(12, 6);

        // snake_case names keep the hand written security SQL readable.
        foreach (var entity in model.Model.GetEntityTypes())
        {
            entity.SetTableName(Snake(entity.GetTableName()!));
            foreach (var property in entity.GetProperties()) property.SetColumnName(Snake(property.Name));
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
            if (entry.State == EntityState.Added && entry.Entity.MerchantId == 0)
                entry.Entity.MerchantId = tenant?.MerchantId ?? 0;
        return base.SaveChangesAsync(cancellationToken);
    }

    private static string Snake(string name) => Boundary().Replace(name, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex Boundary();
}

/// <summary>Used only by `dotnet ef` to build migrations.</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<CuadraDbContext>
{
    public CuadraDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CuadraDbContext>().UseNpgsql("Host=localhost;Database=cuadra").Options);
}
