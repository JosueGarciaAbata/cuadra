using Cuadra.Application;
using Cuadra.Domain;
using Microsoft.AspNetCore.Identity;

namespace Cuadra.Infrastructure.Persistence;

/// <summary>Invented data. A fixed random seed keeps screenshots and tests repeatable.</summary>
public static class DemoData
{
    private static readonly string[] First =
        ["Juan", "Ana", "Luis", "Marta", "Carlos", "Sofía", "Pedro", "Elena", "Diego", "Lucía", "Andrés", "Paola",
         "Jorge", "Camila", "Raúl", "Valeria", "Mateo", "Daniela", "Iván", "Gabriela", "Nicolás", "Renata", "Hugo", "Isabel"];
    private static readonly string[] Last =
        ["Pérez", "Gómez", "Díaz", "Ruiz", "Núñez", "Herrera", "Castillo", "Vargas", "Morales", "Fernández", "Rojas", "Medina",
         "Salazar", "Torres", "Jiménez", "Ortega", "Cevallos", "Mendoza", "Paredes", "Andrade", "Villacís", "Guerrero", "Ponce", "Lara"];
    private static readonly decimal[] Prices = [12.50m, 18.75m, 20m, 30m, 44.50m, 50m, 62m, 80m, 96m, 125m, 155m, 210m, 340m];
    private static readonly (string Name, ChannelType Type)[] Channels =
        [("Pasarela Web", ChannelType.Gateway), ("Banco A", ChannelType.Bank), ("Banco B", ChannelType.Bank),
         ("Pasarela Móvil", ChannelType.Gateway), ("Banco C", ChannelType.Bank), ("Banco D", ChannelType.Bank),
         ("Billetera", ChannelType.Wallet), ("Banco E", ChannelType.Bank), ("Banco F", ChannelType.Bank)];

    public static async Task SeedAsync(CuadraDbContext db, string password, TimeProvider clock)
    {
        await SeedMerchantAsync(db, "Tienda Norte", "norte", 720, 9, password, clock, new Random(42)); // NOSONAR: repeatable fake data
        await SeedMerchantAsync(db, "Café Sur", "sur", 90, 3, password, clock, new Random(7)); // NOSONAR: repeatable fake data
    }

    private static async Task SeedMerchantAsync(CuadraDbContext db, string name, string slug, int count, int channelCount,
        string password, TimeProvider clock, Random random)
    {
        var merchant = new Merchant { Name = name };
        db.Merchants.Add(merchant);
        await db.SaveChangesAsync();
        var id = merchant.Id;
        var today = clock.Today();
        var now = clock.GetUtcNow();
        var hasher = new PasswordHasher<User>();

        foreach (var (userName, email, role) in new[]
                 {
                     ("Sofía Herrera", $"admin@{slug}.demo", Role.Admin),
                     ("Carlos Núñez", $"analista@{slug}.demo", Role.Analyst),
                     ("Elena Vargas", $"auditor@{slug}.demo", Role.Auditor)
                 })
        {
            var user = new User { MerchantId = id, Name = userName, Email = email, Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }

        var rules = new MatchingRules { MerchantId = id };
        db.Rules.Add(rules);
        var channels = Channels.Take(channelCount).Select(c => new Channel { MerchantId = id, Name = c.Name, Type = c.Type }).ToList();
        db.Channels.AddRange(channels);

        BankLine Line(Channel channel, DateOnly date, string payer, decimal amount, int? reference = null)
        {
            var line = new BankLine
            {
                MerchantId = id, Channel = channel, Date = date, Description = payer, Amount = amount,
                Reference = reference, Fingerprint = Guid.NewGuid().ToString("N")
            };
            db.BankLines.Add(line);
            return line;
        }

        void Audit(DateTimeOffset at, string actor, string action) =>
            db.Audit.Add(new AuditEntry { MerchantId = id, At = at, Actor = actor, Action = action });

        var batchable = new List<Order>();
        for (var i = 0; i < count; i++)
        {
            var number = 101 + i;
            var span = Math.Max(today.Day, 21); // stay inside the current month when it is old enough
            var date = today.AddDays(1 - span + i * span / count);
            var channel = channels[random.Next(channels.Count)];
            var order = new Order
            {
                MerchantId = id, Number = number, Customer = $"{First[random.Next(First.Length)]} {Last[random.Next(Last.Length)]}",
                Amount = Prices[random.Next(Prices.Length)], Date = date, Channel = channel
            };
            db.Orders.Add(order);

            var paidOn = date.AddDays(random.Next(2));
            if (paidOn > today) paidOn = today;
            var payer = Text.Normalize(order.Customer);
            int? reference = channel.Type == ChannelType.Gateway ? number : null;
            var paid = order.Amount;
            var roll = random.Next(1000);

            if (roll < 30) { if (roll < 10) batchable.Add(order); }                       // money never arrived
            else
            {
                if (roll < 75) { paid -= 1; reference = null; }                           // bank fee
                else if (roll < 95) { payer = payer[..^3] + payer[^2] + payer[^3] + payer[^1]; reference = null; }
                else if (roll < 108) { payer = "INVERSIONES KM SRL"; reference = null; }  // someone else paid
                else if (roll < 118) { paid -= 10; reference = null; }                    // partial payment
                else if (roll < 130) order.Confirmed = false;                             // lost webhook

                var times = roll is >= 130 and < 142 ? 2 : 1;                             // double charge
                for (var t = 0; t < times; t++)
                    order.Allocations.Add(new Allocation { MerchantId = id, BankLine = Line(channel, paidOn, payer, paid, reference), Amount = paid });
            }

            Matching.Evaluate(order, rules);

            // Older exceptions were already worked by the team; recent ones stay open.
            var age = today.DayNumber - date.DayNumber;
            if (!Matching.IsPending(order.Status) || batchable.Contains(order) || age <= 2 || random.Next(100) >= (age > 7 ? 86 : 45)) continue;

            var approve = order.Allocations.Count > 0;
            var decidedAt = now.AddDays(-Math.Max(0, age - 1 - random.Next(2))).AddMinutes(-random.Next(600));
            order.HumanApproved = approve;
            order.DecisionReason = approve ? "Verificado con el comprobante" : "El cliente no pagó";
            order.DecidedAt = decidedAt;
            Matching.Evaluate(order, rules);
            var agreed = random.Next(100) < 70 + Math.Max(0, 27 - age) / 2;
            order.Proposals.Add(new Proposal
            {
                MerchantId = id, Recommendation = agreed == approve ? "approve" : "reject",
                Explanation = "Propuesta histórica de la demo.", Confidence = 0.8, Model = "semilla",
                CostUsd = 0.00012m + random.Next(20) / 100000m, CreatedAt = decidedAt.AddMinutes(-15)
            });
            Audit(decidedAt, "Carlos Núñez", $"{(approve ? "Aprobó" : "Rechazó")} la orden #{number}");
        }

        // Batch deposits: one bank movement that pays several open orders (manual matching demo).
        foreach (var group in batchable.Chunk(3).Where(g => g.Length == 3).Take(3))
            Line(channels[1], today, "DEPOSITO LOTE VENTANILLA", group.Sum(o => o.Amount));
        foreach (var (payer, amount, daysAgo) in new[]
                 {
                     ("DEPOSITO SIN NOMBRE", 75m, 1), ("TRANSF M ANDRADE", 33.40m, 2), ("ABONO VARIOS", 260m, 3),
                     ("COMERCIAL ZETA CIA", 148.90m, 5), ("DEPOSITO CAJERO", 40m, 8)
                 })
            Line(channels[random.Next(channels.Count)], today.AddDays(-daysAgo), payer, amount);

        for (var d = 9; d >= 0; d--)
            foreach (var channel in channels.Take(3))
            {
                var lines = 8 + random.Next(30);
                db.ImportBatches.Add(new ImportBatch
                {
                    MerchantId = id, Channel = channel, FileName = $"movimientos_{today.AddDays(-d):ddMM}_{channel.Name.Replace(' ', '_')}.csv",
                    FileHash = Guid.NewGuid().ToString("N"), Lines = lines, Matched = lines - random.Next(3), Invalid = 0,
                    At = now.AddDays(-d).AddHours(-2)
                });
                Audit(now.AddDays(-d).AddHours(-2), "Sistema", $"Importó {lines} líneas de {channel.Name}");
            }

        await db.SaveChangesAsync();

        foreach (var order in db.Orders.Local.Where(o => o.MerchantId == id && Matching.IsPending(o.Status)).Take(6))
            db.Notes.Add(new Note { MerchantId = id, OrderId = order.Id, Author = "Carlos Núñez", Text = "Pedí el comprobante al cliente.", At = now.AddHours(-random.Next(48)) });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }
}
