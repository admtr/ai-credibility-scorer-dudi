using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DuDi.Agent.Tools;

/// <summary>
/// Strumień zdarzeń narzędzi (obserwowalność): każde wywołanie z argumentami, wynikiem i czasem.
/// Konsola i aplikacja webowa pokazują z niego oś czasu dochodzenia, a ewaluacja – trajektorię wywołań.
/// Działa tak samo dla narzędzi w procesie i odkrytych przez MCP.
/// </summary>
public sealed class ToolActivityFeed
{
    private readonly List<ToolActivity> history = [];

    public event Action<ToolInvocation>? Started;
    public event Action<ToolActivity>? Completed;

    public IReadOnlyList<ToolActivity> History
    {
        get
        {
            lock (history)
                return history.ToList();
        }
    }

    public void Clear()
    {
        lock (history)
            history.Clear();
    }

    /// <summary>Opakowuje narzędzia tak, żeby raportowały do tego strumienia.</summary>
    public IList<AITool> Observe(IEnumerable<AITool> tools) =>
        tools.Select(t => t is AIFunction f ? new ObservedFunction(f, this) : t).ToList();

    internal void OnStarted(ToolInvocation call) => Started?.Invoke(call);

    internal void OnCompleted(ToolActivity activity)
    {
        lock (history)
            history.Add(activity);

        Completed?.Invoke(activity);
    }

    private sealed class ObservedFunction(AIFunction inner, ToolActivityFeed feed) : DelegatingAIFunction(inner)
    {
        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var args = string.Join(", ", arguments.Where(a => a.Value is not null and not CancellationToken)
                .Select(a => $"{a.Key}: {(a.Value is JsonElement j ? j.ToString() : a.Value)}"));

            feed.OnStarted(new ToolInvocation(Name, args));
            var stopwatch = Stopwatch.StartNew();
            object? result;

            try
            {
                result = await base.InvokeCoreAsync(arguments, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                feed.OnCompleted(new ToolActivity(Name, args, $"BŁĄD: {ex.Message}", stopwatch.Elapsed));
                throw;
            }

            feed.OnCompleted(new ToolActivity(Name, args, Describe(result), stopwatch.Elapsed));
            return result;
        }

        private static string Describe(object? result) => result switch
        {
            null => "",
            string s => s,
            JsonElement j => j.ValueKind == JsonValueKind.String ? j.GetString() ?? "" : j.ToString(),
            _ => JsonSerializer.Serialize(result)
        };
    }
}
