using System.ClientModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;

namespace EmbrFoundryChatSample;

/// <summary>
/// Builds + caches the agent. Agent loop runs locally; only the LLM call hits Foundry.
/// </summary>
public sealed class AgentFactory
{
    private const string SystemInstructions = """
        You are a friendly demo assistant running inside an Embr-hosted .NET app.
        Your language model is served by a deployment in an Azure AI Foundry project,
        but you (the agent) are orchestrated by Microsoft Agent Framework inside the
        app's own process — so you can call local tools.

        When asked about the weather or asked to roll a die, use the provided tools.
        Keep answers short and conversational.
        """;

    private AIAgent? _agent;
    private readonly object _gate = new();

    public AIAgent GetAgent()
    {
        if (_agent is not null) return _agent;
        lock (_gate)
        {
            if (_agent is not null) return _agent;

            var baseUrl = Environment.GetEnvironmentVariable("FOUNDRY_BASE_URL");
            var apiKey = Environment.GetEnvironmentVariable("FOUNDRY_API_KEY");
            var model = Environment.GetEnvironmentVariable("FOUNDRY_MODEL_DEPLOYMENT");

            if (string.IsNullOrWhiteSpace(baseUrl) ||
                string.IsNullOrWhiteSpace(apiKey) ||
                string.IsNullOrWhiteSpace(model))
            {
                throw new InvalidOperationException(
                    "Missing Foundry configuration. Set FOUNDRY_BASE_URL " +
                    "(e.g. https://<resource>.services.ai.azure.com/api/projects/<project>/openai/v1), " +
                    "FOUNDRY_API_KEY, and FOUNDRY_MODEL_DEPLOYMENT. See README.");
            }

            var openAi = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

            var chatClient = openAi.GetChatClient(model).AsIChatClient();

            _agent = new ChatClientAgent(
                chatClient,
                instructions: SystemInstructions,
                tools: [
                    AIFunctionFactory.Create(Tools.GetWeather),
                    AIFunctionFactory.Create(Tools.RollDice),
                ]);
            return _agent;
        }
    }
}
