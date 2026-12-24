using Cuadra.Application;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI.Responses;

#pragma warning disable OPENAI001 // the Responses client is still marked experimental

namespace Cuadra.Infrastructure;

public record OpenAiOptions(string? ApiKey, string Model, decimal InputPricePerMillion, decimal OutputPricePerMillion);

/// <summary>Agent built with Microsoft Agent Framework over the OpenAI Responses API (tools + reasoning).</summary>
public class OpenAiAgentModel(OpenAiOptions options) : IAgentModel
{
    private record Answer(string Recommendation, string Explanation, double Confidence);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.ApiKey);
    public string Name => options.Model;

    public decimal Cost(int inputTokens, int outputTokens) =>
        (inputTokens * options.InputPricePerMillion + outputTokens * options.OutputPricePerMillion) / 1_000_000m;

    public async Task<ModelAnswer> AskAsync(string instructions, string data, IReadOnlyList<AgentTool> tools, CancellationToken ct)
    {
        var agent = new ResponsesClient(options.ApiKey!).AsAIAgent(
            model: options.Model,
            instructions: instructions,
            name: "Conciliador",
            tools: tools.Select(t => (AITool)AIFunctionFactory.Create(t.Function, t.Name, t.Description)).ToList());

        var response = await agent.RunAsync<Answer>(data, cancellationToken: ct);
        var answer = response.Result;

        return new(answer.Recommendation, answer.Explanation, answer.Confidence,
            (int)(response.Usage?.InputTokenCount ?? 0), (int)(response.Usage?.OutputTokenCount ?? 0));
    }
}
