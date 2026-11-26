using DuDi.Agent;
using DuDi.Composition;
using DuDi.Core.Investigation;
using DuDi.Knowledge;
using DuDi.Web.Components;

// Aplikacja webowa DuDi (Blazor Server). Każda karta przeglądarki to osobna rozmowa: własny agent, teczki spraw i oś czasu.
// Domyślnie agent bierze narzędzia z serwera MCP rejestry-pl (Agent:ToolTransport=Mcp); bez serwera przechodzi na narzędzia w procesie.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

var agentOptions = builder.Configuration.GetSection(AgentOptions.SectionName).Get<AgentOptions>() ?? new AgentOptions();
var dataOptions = builder.Configuration.GetSection(DataOptions.SectionName).Get<DataOptions>() ?? new DataOptions();
var knowledgeOptions = builder.Configuration.GetSection(KnowledgeOptions.SectionName).Get<KnowledgeOptions>() ?? new KnowledgeOptions();
var limits = builder.Configuration.GetSection(InvestigationLimits.SectionName).Get<InvestigationLimits>() ?? new InvestigationLimits();

builder.Services.AddSingleton(dataOptions);
builder.Services.AddDuDi(dataOptions, agentOptions, knowledgeOptions, limits);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
