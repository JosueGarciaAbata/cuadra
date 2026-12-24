using Cuadra.Application;
using Cuadra.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cuadra.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCuadra(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<TenantContext>();
        services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<TenantContext>());
        services.AddDbContext<CuadraDbContext>((sp, options) => options
            .UseNpgsql(config.GetConnectionString("App"))
            .AddInterceptors(new TenantConnectionInterceptor(sp.GetRequiredService<TenantContext>())));
        services.AddScoped<ICuadraDb>(sp => sp.GetRequiredService<CuadraDbContext>());

        services.AddSingleton(new OpenAiOptions(config["OPENAI_API_KEY"], config["OPENAI_MODEL"] ?? "gpt-6-luna",
            config.GetValue("OPENAI_INPUT_PRICE", 0.10m), config.GetValue("OPENAI_OUTPUT_PRICE", 0.50m)));
        services.AddSingleton<IAgentModel, OpenAiAgentModel>();
        services.AddSingleton(new AgentOptions(config.GetValue("AGENT_DAILY_LIMIT", 60)));

        services.AddScoped<OrderService>();
        services.AddScoped<ImportService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AgentService>();
        return services;
    }
}
