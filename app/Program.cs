using System.Collections.Concurrent;
using EmbrFoundryChatSample;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;

DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<AgentFactory>();
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

// Per-thread message history (in-memory, not durable). Mirrors the Python sample.
var threads = new ConcurrentDictionary<string, List<ChatMessage>>();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/chat", async (
    [FromBody] ChatRequest req,
    [FromServices] AgentFactory factory) =>
{
    AIAgent agent;
    try
    {
        agent = factory.GetAgent();
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }

    var threadId = string.IsNullOrWhiteSpace(req.ThreadId) ? "default" : req.ThreadId!;
    var history = threads.GetOrAdd(threadId, _ => new List<ChatMessage>());

    var userMessage = new ChatMessage(ChatRole.User, req.Message);
    lock (history) { history.Add(userMessage); }

    List<ChatMessage> snapshot;
    lock (history) { snapshot = history.TakeLast(20).ToList(); }

    try
    {
        var result = await agent.RunAsync(snapshot);
        var reply = result.Text;
        lock (history) { history.Add(new ChatMessage(ChatRole.Assistant, reply)); }
        return Results.Ok(new ChatResponse(reply));
    }
    catch (Exception ex)
    {
        // Roll back the user message so retry isn't polluted by a failed turn.
        lock (history)
        {
            if (history.Count > 0 && history[^1] == userMessage) history.RemoveAt(history.Count - 1);
        }
        return Results.Problem(detail: $"Model call failed: {ex.Message}", statusCode: 502);
    }
});

app.MapPost("/api/reset", (string? thread_id) =>
{
    var tid = string.IsNullOrWhiteSpace(thread_id) ? "default" : thread_id!;
    threads.TryRemove(tid, out _);
    return Results.Ok(new { status = "ok", thread_id = tid });
});

app.MapGet("/api/config", () =>
{
    var baseUrl = Environment.GetEnvironmentVariable("FOUNDRY_BASE_URL") ?? "";
    var apiKey = Environment.GetEnvironmentVariable("FOUNDRY_API_KEY") ?? "";
    var model = Environment.GetEnvironmentVariable("FOUNDRY_MODEL_DEPLOYMENT") ?? "gpt-4o-mini";

    string host = "", project = "";
    if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var parsed))
    {
        host = parsed.Authority;
        var parts = parsed.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var idx = Array.IndexOf(parts, "projects");
        if (idx >= 0 && idx + 1 < parts.Length) project = parts[idx + 1];
    }

    return Results.Ok(new
    {
        model,
        endpoint_configured = !string.IsNullOrEmpty(baseUrl) && !string.IsNullOrEmpty(apiKey),
        base_url = baseUrl,
        host,
        project,
    });
});

app.Run();

public record ChatRequest(string Message, string? ThreadId);
public record ChatResponse(string Reply);
