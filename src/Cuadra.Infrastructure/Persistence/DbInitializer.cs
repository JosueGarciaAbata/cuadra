using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Infrastructure.Persistence;

public static partial class DbInitializer
{
    /// <summary>Runs with the owner connection: migrations, app role password and demo data.</summary>
    public static async Task InitializeAsync(string ownerConnection, string appPassword, string? demoPassword, TimeProvider clock)
    {
        if (!SafePassword().IsMatch(appPassword))
            throw new InvalidOperationException("APP_DB_PASSWORD: usa solo letras, números, punto, guion o guion bajo (mínimo 8).");

        await using var db = new CuadraDbContext(new DbContextOptionsBuilder<CuadraDbContext>().UseNpgsql(ownerConnection).Options);
        await db.Database.MigrateAsync();
        // ALTER ROLE takes no parameters; the value is validated above.
        var sql = "alter role cuadra_app login password '" + appPassword + "'";
        await db.Database.ExecuteSqlRawAsync(sql);

        if (!string.IsNullOrEmpty(demoPassword) && !await db.Merchants.AnyAsync())
            await DemoData.SeedAsync(db, demoPassword, clock);
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]{8,}$")]
    private static partial Regex SafePassword();
}
