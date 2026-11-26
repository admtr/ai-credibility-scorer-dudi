using DuDi.Agent;
using DuDi.Agent.Tools;
using DuDi.Core.Investigation;
using DuDi.Knowledge;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace DuDi.Composition;

/// <summary>Agent gotowy do rozmowy wraz z informacją, skąd pochodzą jego narzędzia.</summary>
public sealed record DuDiAgentHandle(DuDiAgent Agent, ToolActivityFeed Feed, string ToolSource, IReadOnlyList<string> ToolNames, string? Warning);

/// <summary>
/// Składa agenta dla trybu z konfiguracji. W trybie agentowym narzędzia pochodzą z procesu albo – przy
/// <see cref="ToolTransport.Mcp"/> – z serwera MCP rejestry-pl (klient odkrywa je przez tools/list).
/// Gdy serwer MCP nie odpowiada, agent przechodzi na narzędzia w procesie i zgłasza ostrzeżenie.
/// </summary>
public sealed class DuDiAgentFactory(IServiceProvider services, AgentOptions options, bool modelSupportsThinking) : IAsyncDisposable
{
    private McpClient? mcpClient;

    public async Task<DuDiAgentHandle> CreateAsync(CancellationToken cancellationToken = default)
    {
        var feed = services.GetRequiredService<ToolActivityFeed>();
        var chatClient = services.GetRequiredService<IChatClient>();
        var knowledge = services.GetRequiredService<KnowledgeBase>();
        var instructions = SystemPrompt.Compose(options.ContextMode, options.Audience);

        switch (options.ContextMode)
        {
            case ContextMode.Injected:
            {
                var chatOptions = ChatClientFactory.CreateChatOptions(options, null, modelSupportsThinking);
                var agent = new DuDiAgent(chatClient, chatOptions, instructions, services.GetRequiredService<ContextInjector>());
                return new DuDiAgentHandle(agent, feed, "brak – dane dokleja aplikacja", [], null);
            }

            case ContextMode.Tools:
            {
                var tools = feed.Observe(services.GetRequiredService<RegistryTools>().AsAITools());
                var agent = new DuDiAgent(chatClient, ChatClientFactory.CreateChatOptions(options, tools, modelSupportsThinking), instructions);
                return new DuDiAgentHandle(agent, feed, "w procesie (v1: jedno duże narzędzie)", Names(tools), null);
            }
        }

        string? warning = null;
        IList<AITool>? toolList = null;
        Func<CancellationToken, Task<EvidenceSnapshot>>? evidence = null;
        var source = "w procesie";
        var store = services.GetRequiredService<CaseStore>();

        if (options.ToolTransport == ToolTransport.Mcp)
        {
            try
            {
                mcpClient = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
                {
                    Endpoint = new Uri(options.McpEndpoint),
                    Name = "rejestry-pl",
                    ConnectionTimeout = TimeSpan.FromSeconds(5)
                }), cancellationToken: cancellationToken);

                var discovered = await mcpClient.ListToolsAsync(cancellationToken: cancellationToken);
                toolList = discovered.Cast<AITool>().ToList();
                var client = mcpClient;
                evidence = async ct => EvidenceSnapshot.FromJson(ReadText(await client.ReadResourceAsync(McpUris.Cases, cancellationToken: ct)));
                source = $"MCP ({options.McpEndpoint})";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                warning = $"Serwer MCP {options.McpEndpoint} nie odpowiada ({ex.Message}) – używam narzędzi w procesie. Uruchom: dotnet run --project src/DuDi.McpServer";
            }
        }

        toolList ??= services.GetRequiredService<InvestigationTools>().AsAITools();

        var skillsPath = Path.IsPathRooted(options.SkillsPath) ? options.SkillsPath : Path.Combine(AppContext.BaseDirectory, options.SkillsPath);
        var providers = Directory.Exists(skillsPath) ? new List<AIContextProvider> { new AgentSkillsProvider(skillsPath) } : [];

        if (providers.Count == 0)
            warning = (warning is null ? "" : warning + " ") + $"Nie znaleziono katalogu Skills ({skillsPath}).";

        var observed = feed.Observe(toolList);
        var agentic = new DuDiAgent(
            chatClient,
            ChatClientFactory.CreateChatOptions(options, observed, modelSupportsThinking),
            instructions,
            contextProviders: providers,
            reviewMode: options.Review,
            caseStore: evidence is null ? store : null,
            knowledge: knowledge,
            evidence: evidence);

        return new DuDiAgentHandle(agentic, feed, source, Names(observed), warning);
    }

    private static IReadOnlyList<string> Names(IEnumerable<AITool> tools) => tools.Select(t => t.Name).ToList();

    private static string ReadText(ReadResourceResult result) =>
        string.Concat(result.Contents.OfType<TextResourceContents>().Select(c => c.Text));

    public async ValueTask DisposeAsync()
    {
        if (mcpClient is not null)
            await mcpClient.DisposeAsync();
    }
}

/// <summary>Adresy zasobów MCP serwera rejestry-pl.</summary>
public static class McpUris
{
    public const string Cases = "dudi://sprawy";
    public const string RiskRules = "dudi://reguly-ryzyka";
}
