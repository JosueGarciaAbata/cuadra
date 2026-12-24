using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Cuadra.Domain;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Application;

public record ParsedLine(DateOnly Date, string Description, decimal Amount, int? Reference);

public static partial class StatementCsv
{
    public const int MaxLines = 5000;

    [GeneratedRegex(@"#(\d{1,9})")]
    private static partial Regex ReferencePattern();

    /// <summary>Columns: fecha (yyyy-MM-dd or day of month), descripcion, monto.</summary>
    public static (List<ParsedLine> Lines, int Invalid) Parse(string content, DateOnly today)
    {
        var lines = new List<ParsedLine>();
        var invalid = 0;
        foreach (var raw in content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.StartsWith("fecha", StringComparison.OrdinalIgnoreCase)) continue;
            var parts = raw.Split(',');
            if (parts.Length != 3 || !TryDate(parts[0], today, out var date)
                || !decimal.TryParse(parts[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
                || amount <= 0 || amount > 1_000_000 || parts[1].Trim().Length is 0 or > 200)
            {
                invalid++;
                continue;
            }
            var reference = ReferencePattern().Match(parts[1]);
            var payer = ReferencePattern().Replace(parts[1], "").Trim();
            lines.Add(new(date, payer.Length == 0 ? "SIN NOMBRE" : payer, decimal.Round(amount, 2),
                reference.Success ? int.Parse(reference.Groups[1].Value) : null));
        }
        return (lines, invalid);
    }

    private static bool TryDate(string value, DateOnly today, out DateOnly date)
    {
        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return true;
        if (!int.TryParse(value, out var day) || day < 1 || day > DateTime.DaysInMonth(today.Year, today.Month)) return false;
        date = new(today.Year, today.Month, day);
        return true;
    }
}

public class ImportService(ICuadraDb db, ICurrentUser user, TimeProvider clock)
{
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public async Task<ImportResult> ImportAsync(string channelName, string fileName, string content, CancellationToken ct)
    {
        var channel = await db.Channels.FirstOrDefaultAsync(c => c.Name == channelName, ct) ?? throw AppException.Invalid("Canal desconocido.");
        var fileHash = Hash(content);
        if (await db.ImportBatches.AnyAsync(b => b.FileHash == fileHash, ct))
            throw AppException.Conflict("Este archivo ya se importó. No se duplica el dinero.");

        var (parsed, invalid) = StatementCsv.Parse(content, clock.Today());
        if (parsed.Count > StatementCsv.MaxLines) throw AppException.Invalid($"Máximo {StatementCsv.MaxLines} líneas por archivo.");

        var rules = await db.Rules.SingleAsync(ct);
        var open = await db.Orders.WithMoney().Where(o => o.Status == OrderStatus.NoMoney && o.HumanApproved == null).ToListAsync(ct);
        var seen = new Dictionary<string, int>();
        var matched = 0;
        var unmatched = 0;

        foreach (var item in parsed)
        {
            var key = $"{channel.Id}|{item.Date:O}|{item.Description}|{item.Amount}|{item.Reference}";
            seen[key] = seen.GetValueOrDefault(key) + 1;
            var fingerprint = Hash($"{key}|{seen[key]}");
            if (await db.BankLines.AnyAsync(l => l.Fingerprint == fingerprint, ct)) { invalid++; continue; }

            var line = new BankLine
            {
                Channel = channel, Date = item.Date, Description = item.Description,
                Amount = item.Amount, Reference = item.Reference, Fingerprint = fingerprint
            };
            db.BankLines.Add(line);

            var best = open.Select(o => (Order: o, Matching.Score(o, line, line.Amount, rules).Score))
                .Where(c => c.Score >= rules.Agent).OrderByDescending(c => c.Score).FirstOrDefault();
            if (best.Order is null) { unmatched++; continue; }

            best.Order.Allocations.Add(new Allocation { BankLine = line, Amount = line.Amount });
            Matching.Evaluate(best.Order, rules);
            open.Remove(best.Order);
            matched++;
        }

        var safeName = Path.GetFileName(fileName);
        db.ImportBatches.Add(new ImportBatch
        {
            Channel = channel, FileName = safeName.Length > 120 ? safeName[..120] : safeName, FileHash = fileHash,
            Lines = parsed.Count, Matched = matched, Invalid = invalid, At = clock.GetUtcNow()
        });
        db.Log(clock, user.Name, $"Importó {channel.Name}: {matched} cruzadas, {unmatched} sin orden, {invalid} descartadas");
        await db.SaveChangesAsync(ct);
        return new(matched, unmatched, invalid);
    }

    public async Task<List<LineDto>> UnmatchedAsync(CancellationToken ct) =>
        await db.BankLines.AsNoTracking().Where(l => !l.Allocations.Any()).OrderByDescending(l => l.Date).Take(200)
            .Select(l => new LineDto(l.Id, l.Date, l.Description, l.Amount, l.Channel!.Name)).ToListAsync(ct);

    /// <summary>Manual and batch matching: one deposit can pay several orders.</summary>
    public async Task MatchAsync(int lineId, IReadOnlyCollection<int>? orderIds, string? reason, CancellationToken ct)
    {
        reason = reason?.Trim();
        if (orderIds is null || orderIds.Count is 0 or > 100) throw AppException.Invalid("Elige entre 1 y 100 órdenes.");
        if (string.IsNullOrEmpty(reason) || reason.Length > 300) throw AppException.Invalid("Indica el motivo del cruce (máximo 300).");

        var line = await db.BankLines.Include(l => l.Allocations).FirstOrDefaultAsync(l => l.Id == lineId, ct)
            ?? throw AppException.NotFound("el movimiento");
        if (line.Allocations.Count > 0) throw AppException.Conflict("Este movimiento ya está cruzado.");

        var ids = orderIds.Distinct().ToList();
        var orders = await db.Orders.WithMoney().Where(o => ids.Contains(o.Id)).OrderBy(o => o.Number).ToListAsync(ct);
        if (orders.Count != ids.Count) throw AppException.NotFound("alguna de las órdenes");
        if (orders.Any(o => o.Allocations.Count > 0 || o.HumanApproved is not null))
            throw AppException.Conflict("Solo se cruzan órdenes sin dinero y sin decisión.");

        var rules = await db.Rules.SingleAsync(ct);
        var owed = orders.Sum(o => o.Amount);
        if (Math.Abs(owed - line.Amount) > rules.Tolerance * orders.Count)
            throw AppException.Conflict($"Las órdenes suman {owed:0.00} y el movimiento {line.Amount:0.00}.");

        var remaining = line.Amount;
        for (var i = 0; i < orders.Count; i++)
        {
            // The last order absorbs the difference so allocations always add up to the line.
            var amount = i == orders.Count - 1 ? remaining : Math.Min(orders[i].Amount, remaining);
            remaining -= amount;
            orders[i].Allocations.Add(new Allocation { BankLine = line, Amount = amount });
            orders[i].HumanApproved = true;
            orders[i].DecisionReason = reason;
            orders[i].DecidedAt = clock.GetUtcNow();
            Matching.Evaluate(orders[i], rules);
        }

        db.Log(clock, user.Name, $"Cruce manual de {line.Amount:0.00} con {orders.Count} orden(es): {reason}");
        await db.SaveChangesAsync(ct);
    }
}
