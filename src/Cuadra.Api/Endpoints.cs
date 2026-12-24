using System.Text;
using Cuadra.Application;
using Cuadra.Domain;
using Cuadra.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cuadra.Api;

public record LoginRequest(string? Email, string? Password);
public record NewOrderRequest(string? Customer, decimal Amount, string? Channel);
public record DecisionRequest(bool Approve, string? Reason);
public record NoteRequest(string? Text);
public record MatchRequest(int[]? OrderIds, string? Reason);

public static class Endpoints
{
    private const long MaxUpload = 1_000_000;

    public static void MapCuadra(this WebApplication app)
    {
        app.MapPost("/api/auth/login", LoginAsync).RequireRateLimiting(Policies.Login);

        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/channels", (ReportService s, CancellationToken ct) => s.ChannelsAsync(ct));
        api.MapGet("/dashboard", (string? channel, ReportService s, CancellationToken ct) => s.DashboardAsync(channel, ct));
        api.MapGet("/metrics", (ReportService s, CancellationToken ct) => s.MetricsAsync(ct));
        api.MapGet("/rules", (ReportService s, CancellationToken ct) => s.RulesAsync(ct));
        api.MapPut("/rules", (RulesDto body, ReportService s, CancellationToken ct) => s.UpdateRulesAsync(body, ct))
            .RequireAuthorization(Policies.Admin);

        api.MapGet("/orders", (OrderService s, CancellationToken ct, string? channel, string? filter, string? search, int page = 1, int pageSize = 15) =>
            s.ListAsync(channel, filter, search, page, pageSize, ct));
        api.MapGet("/orders/export", async (OrderService s, CancellationToken ct) =>
            Results.File(Encoding.UTF8.GetBytes(await s.ExportCsvAsync(ct)), "text/csv", "conciliacion.csv"));
        api.MapGet("/orders/{id:int}", (int id, OrderService s, CancellationToken ct) => s.GetAsync(id, ct));
        api.MapPost("/orders", (NewOrderRequest body, OrderService s, CancellationToken ct) =>
            s.CreateAsync(body.Customer, body.Amount, body.Channel, ct)).RequireAuthorization(Policies.Write);
        api.MapPost("/orders/{id:int}/decision", async (int id, DecisionRequest body, OrderService s, CancellationToken ct) =>
        {
            var order = await s.DecideAsync(id, body.Approve, body.Reason, ct);
            AppMetrics.Decisions.WithLabels(body.Approve ? "approve" : "reject").Inc();
            return order;
        }).RequireAuthorization(Policies.Write);
        api.MapPost("/orders/{id:int}/notes", async (int id, NoteRequest body, OrderService s, CancellationToken ct) =>
        {
            await s.AddNoteAsync(id, body.Text, ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.Write);
        api.MapPost("/orders/{id:int}/analyze", (int id, AgentService s, CancellationToken ct) =>
            AgentWorker.AnalyzeAsync(s, id, ct)).RequireAuthorization(Policies.Write);

        api.MapGet("/lines/unmatched", (ImportService s, CancellationToken ct) => s.UnmatchedAsync(ct));
        api.MapPost("/lines/{id:int}/match", async (int id, MatchRequest body, ImportService s, CancellationToken ct) =>
        {
            await s.MatchAsync(id, body.OrderIds, body.Reason, ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.Write);

        api.MapPost("/imports", ImportAsync).RequireAuthorization(Policies.Write).DisableAntiforgery();
        api.MapGet("/imports", (CuadraDbContext db, CancellationToken ct) => db.ImportBatches.AsNoTracking()
            .OrderByDescending(b => b.At).Take(50)
            .Select(b => new ImportDto(b.At, b.Channel!.Name, b.FileName, b.Lines, b.Matched, b.Invalid)).ToListAsync(ct));

        api.MapGet("/users", (CuadraDbContext db, CancellationToken ct) => db.Users.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new { u.Name, u.Email, u.Role }).ToListAsync(ct)).RequireAuthorization(Policies.Admin);

        api.MapGet("/audit", async (CuadraDbContext db, CancellationToken ct, int page = 1) =>
        {
            var items = await db.Audit.AsNoTracking().OrderByDescending(a => a.At)
                .Skip((Math.Clamp(page, 1, 100_000) - 1) * 20).Take(20)
                .Select(a => new AuditDto(a.At, a.Actor, a.Action)).ToListAsync(ct);
            return new Page<AuditDto>(items, await db.Audit.CountAsync(ct));
        }).RequireAuthorization(Policies.Audit);
    }

    private static async Task<IResult> LoginAsync(LoginRequest body, CuadraDbContext db, TenantContext tenant, Tokens tokens, CancellationToken ct)
    {
        var email = body.Email?.Trim().ToLowerInvariant() ?? "";
        tenant.LoginEmail = email;
        var user = email.Length == 0 ? null : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is null || new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, body.Password ?? "")
            == PasswordVerificationResult.Failed)
            return Results.Json(new { error = "Correo o contraseña incorrectos." }, statusCode: 401);

        tenant.MerchantId = user.MerchantId;
        var merchant = await db.Merchants.AsNoTracking().SingleAsync(ct);
        return Results.Ok(new { token = tokens.Create(user), user.Name, role = user.Role.ToString(), merchant = merchant.Name });
    }

    private static async Task<ImportResult> ImportAsync(IFormFile file, [Microsoft.AspNetCore.Mvc.FromForm] string channel,
        ImportService service, CancellationToken ct)
    {
        if (file.Length is 0 or > MaxUpload) throw AppException.Invalid("El archivo debe pesar entre 1 byte y 1 MB.");
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        var result = await service.ImportAsync(channel, file.FileName, await reader.ReadToEndAsync(ct), ct);
        AppMetrics.ImportLines.WithLabels("matched").Inc(result.Matched);
        AppMetrics.ImportLines.WithLabels("unmatched").Inc(result.Unmatched);
        AppMetrics.ImportLines.WithLabels("invalid").Inc(result.Invalid);
        return result;
    }
}
