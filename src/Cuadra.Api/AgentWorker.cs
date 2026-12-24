using Cuadra.Application;
using Cuadra.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace Cuadra.Api;

public static class AppMetrics
{
    public static readonly Counter AgentCalls = Prometheus.Metrics.CreateCounter("cuadra_agent_calls_total", "Agent calls.", "result");
    public static readonly Counter AgentCost = Prometheus.Metrics.CreateCounter("cuadra_agent_cost_usd_total", "Estimated agent spend in USD.");
    public static readonly Histogram AgentSeconds = Prometheus.Metrics.CreateHistogram("cuadra_agent_duration_seconds", "Agent call duration.");
    public static readonly Counter ImportLines = Prometheus.Metrics.CreateCounter("cuadra_import_lines_total", "Imported statement lines.", "result");
    public static readonly Counter Decisions = Prometheus.Metrics.CreateCounter("cuadra_decisions_total", "Human decisions.", "decision");
}

/// <summary>Analyzes open exceptions in the background, one merchant at a time.</summary>
public class AgentWorker(IServiceScopeFactory scopes, IAgentModel model, ILogger<AgentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!model.IsConfigured)
        {
            logger.LogInformation("Agent disabled: OPENAI_API_KEY is empty.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await RunOnceAsync(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                AppMetrics.AgentCalls.WithLabels("error").Inc();
                logger.LogWarning("Agent run failed: {Message}", ex.Message);
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        List<int> merchants;
        await using (var scope = scopes.CreateAsyncScope())
            merchants = await scope.ServiceProvider.GetRequiredService<CuadraDbContext>()
                .Database.SqlQuery<int>($"select merchant_ids() as \"Value\"").ToListAsync(ct);

        foreach (var merchant in merchants)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().MerchantId = merchant;
            var agent = scope.ServiceProvider.GetRequiredService<AgentService>();

            foreach (var order in await agent.PendingWithoutProposalAsync(5, ct))
                await AnalyzeAsync(agent, order, ct);
        }
    }

    public static async Task<ProposalDto> AnalyzeAsync(AgentService agent, int orderId, CancellationToken ct)
    {
        using var timer = AppMetrics.AgentSeconds.NewTimer();
        var (proposal, cost) = await agent.AnalyzeAsync(orderId, ct);
        AppMetrics.AgentCalls.WithLabels("ok").Inc();
        AppMetrics.AgentCost.Inc((double)cost);
        return proposal;
    }
}
