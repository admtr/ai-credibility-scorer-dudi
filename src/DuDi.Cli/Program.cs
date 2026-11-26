using System.Text;
using DuDi.Agent;
using DuDi.Cli;
using DuDi.Composition;
using DuDi.Core.Investigation;
using DuDi.Core.Registry;
using DuDi.Knowledge;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

// Konfiguracja: appsettings.json → zmienne środowiskowe (np. Agent__Model=...) → argumenty (--Agent:Model=...).
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

var agentOptions = builder.Configuration.GetSection(AgentOptions.SectionName).Get<AgentOptions>() ?? new AgentOptions();
var dataOptions = builder.Configuration.GetSection(DataOptions.SectionName).Get<DataOptions>() ?? new DataOptions();
var knowledgeOptions = builder.Configuration.GetSection(KnowledgeOptions.SectionName).Get<KnowledgeOptions>() ?? new KnowledgeOptions();
var limits = builder.Configuration.GetSection(InvestigationLimits.SectionName).Get<InvestigationLimits>() ?? new InvestigationLimits();

try
{
    builder.Services
        .AddDuDiCore(limits)
        .AddDuDiSources(dataOptions)
        .AddDuDiKnowledge(knowledgeOptions);
}
catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or FormatException)
{
    ConsoleUi.Error($"Nie udało się wczytać symulowanej bazy: {ex.Message}");
    return 1;
}

ConsoleUi.Accent("DuDi – asystent do wstępnej weryfikacji kontrahentów");
ConsoleUi.Dim($"Model: {agentOptions.Model} ({agentOptions.Provider}, {agentOptions.Endpoint}), temperatura {agentOptions.Temperature}");
ConsoleUi.Dim($"Tryb: {Describe(agentOptions)}");

if (dataOptions.Source == DataSourceKind.Mock)
    ConsoleUi.Warning($"Dane: symulowana baza {ContextBuilder.TestDataMarker} – fikcyjne firmy, nie prawdziwe rejestry.");
else
    ConsoleUi.Dim("Dane: prawdziwe rejestry – Biała lista VAT i KRS (HTTP), lista sankcyjna UE (CSV). CRBR i powiązania: brak publicznego API.");

var modelCheck = await ModelStartupCheck.RunAsync(agentOptions, requiresTools: agentOptions.ContextMode != ContextMode.Injected);

if (!modelCheck.Ready)
    return 1;

builder.Services.AddDuDiAgent(agentOptions, dataOptions.Source == DataSourceKind.Mock, modelCheck.SupportsThinking);
builder.Services.AddScoped<ChatLoop>();

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();

var handle = await scope.ServiceProvider.GetRequiredService<DuDiAgentFactory>().CreateAsync();
ConsoleUi.Dim($"Narzędzia: {handle.ToolSource}{(handle.ToolNames.Count > 0 ? $" – {string.Join(", ", handle.ToolNames)}" : "")}");

if (handle.Warning is not null)
    ConsoleUi.Warning(handle.Warning);

var demoCatalog = host.Services.GetService<IDemoCompanyCatalog>();

if (demoCatalog is { UnavailableSources.Count: > 0 })
    ConsoleUi.Warning($"Symulowana awaria źródeł: {string.Join(", ", demoCatalog.UnavailableSources)}");

await scope.ServiceProvider.GetRequiredService<ChatLoop>().RunAsync(handle);
return 0;

static string Describe(AgentOptions o) => o.ContextMode switch
{
    ContextMode.Agentic => $"agentowy – dochodzenie narzędziami, Skills, RAG, Recenzent ({o.Review}), odbiorca: {o.Audience}",
    ContextMode.Tools => "v1 – jedno narzędzie sprawdz_kontrahenta",
    _ => "kontekst wstrzykiwany przez aplikację (bez narzędzi)"
};
