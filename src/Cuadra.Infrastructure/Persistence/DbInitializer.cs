using Microsoft.EntityFrameworkCore;

namespace Cuadra.Infrastructure.Persistence;

public static class DbInitializer
{
    /// <summary>Runs with the owner connection: migrations, app role password and demo data.</summary>
    public static async Task InitializeAsync(string ownerConnection, string appPassword, string? demoPassword, TimeProvider clock)
    {
        if (appPassword.Length < 8) throw new InvalidOperationException("APP_DB_PASSWORD debe tener al menos 8 caracteres.");

        await using var db = new CuadraDbContext(new DbContextOptionsBuilder<CuadraDbContext>().UseNpgsql(ownerConnection).Options);
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlAsync($"select set_app_password({appPassword})");

        if (!string.IsNullOrEmpty(demoPassword) && !await db.Merchants.AnyAsync())
            await DemoData.SeedAsync(db, demoPassword, clock);
    }
}
