namespace DuDi.Agent;

/// <summary>
/// Warstwowa architektura promptów. Każda warstwa to osobny plik Markdown (łatwo czytać, porównywać i iterować):
/// rdzeń (zasady nie do złamania) + tryb pracy (jak korzystać z narzędzi) + format odpowiedzi + odbiorca.
/// Procedury konkretnych zadań nie siedzą w prompcie – są w Skills, ładowanych na żądanie.
/// Tryby Tools i Injected używają zamrożonego promptu v1 (mode-tools.md) jako punktu odniesienia w ewaluacji.
/// </summary>
public static class SystemPrompt
{
    public static string Load() => Compose(ContextMode.Tools, Audience.Ksiegowa);

    public static string Compose(ContextMode mode, Audience audience) => mode switch
    {
        ContextMode.Agentic => string.Join("\n\n",
            Read("core.md"),
            Read("mode-agentic.md"),
            Read("format.md"),
            Read(audience == Audience.Compliance ? "audience-compliance.md" : "audience-ksiegowa.md")),
        _ => Read("mode-tools.md")
    };

    public static string Reviewer() => Read("reviewer.md");

    public static string Read(string file)
    {
        var resourceName = $"DuDi.Agent.Prompts.{file}";
        using var stream = typeof(SystemPrompt).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Brak zasobu {resourceName} w assembly DuDi.Agent.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd().Trim();
    }
}
