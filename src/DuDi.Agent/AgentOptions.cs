namespace DuDi.Agent;

public enum LlmProvider
{
    /// <summary>Lokalna Ollama.</summary>
    Ollama,

    /// <summary>Dowolne API zgodne z OpenAI, np. PCSS (https://llm.hpc.psnc.pl).</summary>
    OpenAICompatible
}

public enum ContextMode
{
    /// <summary>
    /// Domyślny tryb agentowy: osobne narzędzia dla każdego rejestru, teczka sprawy, obowiązkowe minimum i budżet pilnowane w kodzie,
    /// Skills, RAG z przepisów, weryfikacja cytatów i Recenzent.
    /// </summary>
    Agentic,

    /// <summary>Punkt odniesienia v1: jedno duże narzędzie sprawdz_kontrahenta wykonujące stały łańcuch zapytań.</summary>
    Tools,

    /// <summary>Aplikacja rozpoznaje NIP w wiadomości i sama dokleja dane kontrahenta do kontekstu (bez tool callingu).</summary>
    Injected
}

/// <summary>Odbiorca odpowiedzi – warstwa promptu dobierana do użytkownika.</summary>
public enum Audience
{
    /// <summary>Księgowa / dział zakupów: prosty język.</summary>
    Ksiegowa,

    /// <summary>Compliance / prawnik: terminologia i pełne podstawy prawne.</summary>
    Compliance
}

/// <summary>Kiedy włączać Recenzenta (zasada czterech oczu).</summary>
public enum ReviewMode
{
    /// <summary>Bez Recenzenta.</summary>
    Off,

    /// <summary>Tylko gdy program wykrył problem z cytatami lub werdyktem (domyślnie – oszczędza wywołania modelu).</summary>
    OnIssues,

    /// <summary>Recenzent sprawdza każdy raport.</summary>
    Always
}

/// <summary>Sekcja <c>Agent</c> w appsettings.json. Zmiana modelu lub dostawcy nie wymaga zmian w kodzie.</summary>
public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    public LlmProvider Provider { get; set; } = LlmProvider.Ollama;

    public string Endpoint { get; set; } = "http://localhost:11434";

    public string Model { get; set; } = "qwen3:4b";

    /// <summary>Niska temperatura: chcemy powtarzalnych, rzeczowych odpowiedzi.</summary>
    public float Temperature { get; set; } = 0.2f;

    /// <summary>
    /// Okno kontekstu (Ollama: <c>num_ctx</c>). Ustawiamy jawnie – przy domyślnym, małym oknie model po cichu
    /// „zapomina” dane kontrahenta z początku rozmowy.
    /// </summary>
    public int ContextWindow { get; set; } = 16384;

    /// <summary>Tryb „thinking” (Qwen3). Wyłączony – w czacie liczy się czas odpowiedzi.</summary>
    public bool Thinking { get; set; }

    public ContextMode ContextMode { get; set; } = ContextMode.Agentic;

    public Audience Audience { get; set; } = Audience.Ksiegowa;

    public ReviewMode Review { get; set; } = ReviewMode.OnIssues;

    /// <summary>Katalog ze Skills (pliki SKILL.md) – ścieżka względna liczona od katalogu aplikacji.</summary>
    public string SkillsPath { get; set; } = "Skills";

    /// <summary>
    /// Skąd agent bierze narzędzia trybu agentowego: InProcess (bezpośrednio) albo Mcp (klient MCP łączy się z serwerem rejestry-pl).
    /// </summary>
    public ToolTransport ToolTransport { get; set; } = ToolTransport.InProcess;

    /// <summary>Adres serwera MCP rejestry-pl (dla <see cref="ToolTransport.Mcp"/>).</summary>
    public string McpEndpoint { get; set; } = "http://localhost:5180/mcp";

    /// <summary>Nazwa zmiennej środowiskowej z kluczem API (tylko dla <see cref="LlmProvider.OpenAICompatible"/>).</summary>
    public string ApiKeyEnvironmentVariable { get; set; } = "LLM_API_KEY";
}

public enum ToolTransport
{
    InProcess,
    Mcp
}
