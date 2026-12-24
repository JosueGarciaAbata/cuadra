using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Cuadra.Api;
using Cuadra.Application;
using Cuadra.Infrastructure;
using Cuadra.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddCuadra(config);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<Tokens>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<Tokens>((o, tokens) =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = tokens.Validation;
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Write, p => p.RequireRole("Admin", "Analyst"))
    .AddPolicy(Policies.Admin, p => p.RequireRole("Admin"))
    .AddPolicy(Policies.Audit, p => p.RequireRole("Admin", "Auditor"));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // The API is only reachable through nginx, which sets X-Real-IP.
    o.AddPolicy(Policies.Login, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Request.Headers["X-Real-IP"].FirstOrDefault() ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
if (config.GetValue("AGENT_AUTO", true)) builder.Services.AddHostedService<AgentWorker>();

var app = builder.Build();

if (config.GetConnectionString("Owner") is { Length: > 0 } owner)
    await DbInitializer.InitializeAsync(owner, config["APP_DB_PASSWORD"] ?? "", config["DEMO_PASSWORD"], TimeProvider.System);

app.UseMiddleware<ErrorMiddleware>();
app.UseRouting();
app.UseHttpMetrics();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<TenantMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapMetrics("/metrics");
app.MapCuadra();
app.Run();

public partial class Program;
