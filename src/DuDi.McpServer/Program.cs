using System.ComponentModel;
using System.Text;
using DuDi.Agent;
using DuDi.Agent.Tools;
using DuDi.Composition;
using DuDi.Core.Investigation;
using DuDi.Core.Risk;
using DuDi.Knowledge;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;

// Serwer MCP „rejestry-pl”. Te same narzędzia dochodzenia, z których agent DuDi korzysta w procesie,
// udostępnione standardowym protokołem: dla aplikacji webowej DuDi, Claude Desktop/Code, VS Code, MCP Inspector.
// MCP nie wymaga LLM – Inspector wywołuje narzędzia bez modelu. Werdykt nadal liczą reguły w kodzie.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

var data = builder.Configuration.GetSection(DataOptions.SectionName).Get<DataOptions>() ?? new DataOptions();
var limits = builder.Configuration.GetSection(InvestigationLimits.SectionName).Get<InvestigationLimits>() ?? new InvestigationLimits();
var knowledgeOptions = builder.Configuration.GetSection(KnowledgeOptions.SectionName).Get<KnowledgeOptions>() ?? new KnowledgeOptions();

// Domena serwera: osobny kontener z jedną szafą teczek na cały proces (identyfikatory spraw S1, S2, …).
// Celowo oddzielony od kontenera ASP.NET – narzędzia MCP muszą istnieć przed zbudowaniem aplikacji.
#pragma warning disable ASP0000
var domain = new ServiceCollection()
    .AddDuDiCore(limits)
    .AddDuDiSources(data)
    .AddDuDiKnowledge(knowledgeOptions)
    .AddSingleton(new ContextBuilder(data.Source == DataSourceKind.Mock))
    .AddScoped<InvestigationTools>()
    .BuildServiceProvider();
#pragma warning restore ASP0000
var scope = domain.CreateScope();
var tools = scope.ServiceProvider.GetRequiredService<InvestigationTools>();
var store = scope.ServiceProvider.GetRequiredService<CaseStore>();
var knowledge = scope.ServiceProvider.GetRequiredService<KnowledgeBase>();

// Tools – „zrób coś”: model (przez klienta MCP) wybiera i wywołuje.
var mcpTools = tools.AsAITools().OfType<AIFunction>().Select(f => McpServerTool.Create(f)).ToList();

// Resources – „przeczytaj coś”: dane i kontekst wybierane przez aplikację.
var resources = new List<McpServerResource>
{
    McpServerResource.Create(() => EvidenceSnapshot.From(store).ToJson(), new McpServerResourceCreateOptions
    {
        UriTemplate = McpUris.Cases,
        Name = "teczki-spraw",
        Description = "Wszystkie teczki spraw z faktami [F#] i werdyktami wyliczonymi przez program (JSON). Używane do weryfikacji cytatów i przez Recenzenta.",
        MimeType = "application/json"
    }),
    McpServerResource.Create(DescribeRules, new McpServerResourceCreateOptions
    {
        UriTemplate = McpUris.RiskRules,
        Name = "reguly-ryzyka",
        Description = "Opis reguł oceny ryzyka, poziomów kontroli i limitów dochodzenia (Markdown).",
        MimeType = "text/markdown"
    }),
    McpServerResource.Create(() => string.Join("\n\n", knowledge.Chunks.Select(c => $"## {c.Id} | {c.Title}\n{c.Citation}\n{c.Text}\nŹródło: {c.Url}")),
        new McpServerResourceCreateOptions
        {
            UriTemplate = "dudi://przepisy",
            Name = "baza-przepisow",
            Description = "Baza wiedzy RAG: streszczenia przepisów i procedur weryfikacji kontrahentów (Markdown).",
            MimeType = "text/markdown"
        })
};

// Prompts – „podpowiedź, jak pracować”: szablony wybierane jawnie przez użytkownika (np. /raport-kontrahenta).
var prompts = new List<McpServerPrompt>
{
    McpServerPrompt.Create(
        ([Description("NIP kontrahenta")] string nip, [Description("Poziom kontroli: szybki, standard, wzmozony")] string poziom = "standard") =>
            $"Przeprowadź weryfikację kontrahenta o NIP {nip} na poziomie „{poziom}” narzędziami serwera rejestry-pl: " +
            "rozpocznij_sprawe, biala_lista, a dalej rejestry wynikające z faktów; na koniec ocen_ryzyko. " +
            "Przygotuj raport: Werdykt (dokładnie z ocen_ryzyko), Co sprawdziliśmy, Co budzi wątpliwości (z podstawą prawną [P:…]), " +
            "Czego nie sprawdzono, Co zrobić. Każdy fakt cytuj identyfikatorem [F#].",
        new McpServerPromptCreateOptions { Name = "raport-kontrahenta", Description = "Pełny raport ryzyka kontrahenta po NIP-ie." }),
    McpServerPrompt.Create(
        ([Description("NIP wystawcy faktury")] string nip, [Description("Numer rachunku z faktury")] string rachunek,
         [Description("Kwota brutto w zł")] string kwota) =>
            $"Sprawdź, czy mogę zapłacić fakturę: NIP {nip}, rachunek {rachunek}, kwota {kwota} zł brutto. " +
            "Otwórz sprawę na poziomie „szybki” z rachunkiem i kwotą, wywołaj biala_lista i ocen_ryzyko. " +
            "Jeśli rachunku nie ma na Białej liście, wyjaśnij skutki (szukaj_przepisu: art. 117ba Ordynacji, art. 15d CIT, ZAW-NR) i podaj, co zrobić.",
        new McpServerPromptCreateOptions { Name = "sprawdz-fakture", Description = "Kontrola płatności faktury: rachunek na Białej liście i skutki powyżej 15 000 zł." })
};

builder.Services.AddMcpServer(o => o.ServerInfo = new() { Name = "rejestry-pl", Version = "1.0.0" })
    .WithHttpTransport()
    .WithTools(mcpTools)
    .WithResources(resources)
    .WithPrompts(prompts);

var app = builder.Build();
app.MapMcp("/mcp");
app.MapGet("/", () => Results.Text(
    $"Serwer MCP rejestry-pl działa. Endpoint: /mcp (Streamable HTTP). Dane: {data.Source}. " +
    $"Narzędzia: {string.Join(", ", mcpTools.Select(t => t.ProtocolTool.Name))}. " +
    "Podgląd: npx @modelcontextprotocol/inspector (transport Streamable HTTP, adres http://localhost:5180/mcp).", "text/plain; charset=utf-8"));

app.Run();

string DescribeRules()
{
    var sb = new StringBuilder("# Reguły oceny ryzyka DuDi\n\nWerdykt = najwyższa waga wśród ustaleń (brak ustaleń = NISKIE). Źródło, które nie odpowiedziało, daje NIE SPRAWDZONO, nigdy „OK”.\n\n");
    sb.AppendLine("| Kod ustalenia | Znaczenie |\n|---|---|");

    foreach (var field in typeof(FindingCodes).GetFields())
        sb.AppendLine($"| {field.GetValue(null)} | {field.Name} |");

    sb.AppendLine($"\n## Limity dochodzenia\n- maks. {limits.MaxToolCalls} zapytań na sprawę\n- maks. {limits.MaxRelationDepth} poziomy powiązań\n" +
                  $"- powyżej {limits.RelatedCompaniesWithoutConsent} firm powiązanych wymagana zgoda użytkownika\n- próg płatności: {limits.PaymentThreshold:N0} zł");
    sb.AppendLine("\n## Poziomy kontroli\n- szybki: Biała lista + rachunek\n- standard: + KRS, CRBR, sankcje (firma, zarząd, beneficjenci)\n- wzmożony: + powiązania całego zarządu");
    return sb.ToString();
}
