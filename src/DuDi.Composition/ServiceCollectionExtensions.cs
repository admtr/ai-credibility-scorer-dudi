using DuDi.Agent;
using DuDi.Agent.Tools;
using DuDi.Core.Investigation;
using DuDi.Core.Registry;
using DuDi.Core.Risk;
using DuDi.Core.Risk.Rules;
using DuDi.Core.Verification;
using DuDi.Knowledge;
using DuDi.Sources.Live;
using DuDi.Sources.Mock;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;

namespace DuDi.Composition;

/// <summary>
/// Moduły rejestracji zależności (Composition Root) dla warstw Core, Sources, Knowledge i Agent.
/// Stan rozmowy (teczki spraw, agent, oś czasu narzędzi) jest rejestrowany jako Scoped – jedna rozmowa = jeden zakres
/// (w konsoli jeden na całą sesję, w aplikacji webowej jeden na użytkownika/kartę przeglądarki).
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDuDiCore(this IServiceCollection services, InvestigationLimits? limits = null)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(limits ?? new InvestigationLimits());

        services.AddSingleton<IRiskRule, VatStatusRiskRule>();
        services.AddSingleton<IRiskRule, BankAccountRiskRule>();
        services.AddSingleton<IRiskRule, KrsStatusRiskRule>();
        services.AddSingleton<IRiskRule, CompanyAgeRiskRule>();
        services.AddSingleton<IRiskRule, BeneficialOwnersRiskRule>();
        services.AddSingleton<IRiskRule, SanctionsRiskRule>();
        services.AddSingleton<IRiskRule, RelationsRiskRule>();

        services.AddSingleton<IRiskScorer, RiskScorer>();
        services.AddSingleton<CounterpartyVerifier>();
        services.AddSingleton<ICounterpartyVerifier>(sp => sp.GetRequiredService<CounterpartyVerifier>());

        services.AddScoped<CaseStore>();
        services.AddScoped<InvestigationService>();

        return services;
    }

    public static IServiceCollection AddDuDiSources(this IServiceCollection services, DataOptions dataOptions)
    {
        if (dataOptions.Source == DataSourceKind.Mock)
        {
            var mockSource = new MockRegistrySource(dataOptions.Mock);

            services.AddSingleton(mockSource);
            services.AddSingleton<IVatWhiteListSource>(sp => sp.GetRequiredService<MockRegistrySource>());
            services.AddSingleton<IKrsSource>(sp => sp.GetRequiredService<MockRegistrySource>());
            services.AddSingleton<ICrbrSource>(sp => sp.GetRequiredService<MockRegistrySource>());
            services.AddSingleton<ISanctionsSource>(sp => sp.GetRequiredService<MockRegistrySource>());
            services.AddSingleton<IPersonRelationsSource>(sp => sp.GetRequiredService<MockRegistrySource>());
            services.AddSingleton<IDemoCompanyCatalog>(sp => sp.GetRequiredService<MockRegistrySource>());
            return services;
        }

        var live = dataOptions.Live;
        services.AddSingleton(live);

        // Ogólna nazwa klienta – bez danych użytkownika ani projektu.
        void Configure(HttpClient client, string baseUrl)
        {
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = live.Timeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DuDi/1.0");
        }

        services.AddHttpClient<WhiteListHttpSource>(c => Configure(c, live.WhiteListBaseUrl));
        services.AddHttpClient<KrsHttpSource>(c => Configure(c, live.KrsBaseUrl));
        services.AddHttpClient<EuSanctionsFileSource>(c =>
        {
            c.Timeout = TimeSpan.FromMinutes(2);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("DuDi/1.0");
        });

        // Typowane klienty HTTP są przejściowe – trzymamy po jednym egzemplarzu, bo mają własny cache odpowiedzi.
        services.AddSingleton<IVatWhiteListSource>(sp => sp.GetRequiredService<WhiteListHttpSource>());
        services.AddSingleton<IKrsSource>(sp => sp.GetRequiredService<KrsHttpSource>());
        services.AddSingleton<ISanctionsSource>(sp => sp.GetRequiredService<EuSanctionsFileSource>());
        services.AddSingleton<NoPublicApiSource>();
        services.AddSingleton<ICrbrSource>(sp => sp.GetRequiredService<NoPublicApiSource>());
        services.AddSingleton<IPersonRelationsSource>(sp => sp.GetRequiredService<NoPublicApiSource>());

        return services;
    }

    public static IServiceCollection AddDuDiKnowledge(this IServiceCollection services, KnowledgeOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton(_ => KnowledgeBase.Load(options, options.UseEmbeddings
            ? new OllamaApiClient(new Uri(options.EmbeddingEndpoint), options.EmbeddingModel)
            : null));

        return services;
    }

    public static IServiceCollection AddDuDiAgent(
        this IServiceCollection services,
        AgentOptions agentOptions,
        bool isTestData,
        bool modelSupportsThinking)
    {
        services.AddSingleton(agentOptions);
        services.AddSingleton(new ContextBuilder(isTestData));
        services.AddSingleton<IChatClient>(_ => ChatClientFactory.Create(agentOptions));

        services.AddScoped<RegistryTools>();
        services.AddScoped<ContextInjector>();
        services.AddScoped<InvestigationTools>();
        services.AddScoped<ToolActivityFeed>();
        services.AddScoped(sp => new DuDiAgentFactory(sp, agentOptions, modelSupportsThinking));

        return services;
    }

    /// <summary>Wszystko naraz – wygodne w aplikacji webowej i testach.</summary>
    public static IServiceCollection AddDuDi(this IServiceCollection services, DataOptions data, AgentOptions agent,
        KnowledgeOptions knowledge, InvestigationLimits limits, bool modelSupportsThinking = false) =>
        services
            .AddDuDiCore(limits)
            .AddDuDiSources(data)
            .AddDuDiKnowledge(knowledge)
            .AddDuDiAgent(agent, data.Source == DataSourceKind.Mock, modelSupportsThinking);
}
