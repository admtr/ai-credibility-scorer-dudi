using System.Runtime.CompilerServices;
using System.Text;
using DuDi.Agent.Tools;
using DuDi.Core.Investigation;
using DuDi.Knowledge;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace DuDi.Agent;

public enum AgentChunkKind
{
    /// <summary>Fragment odpowiedzi Śledczego.</summary>
    Answer,

    /// <summary>Uwagi Recenzenta / walidatora cytatów.</summary>
    Review,

    /// <summary>Fragment poprawionej odpowiedzi po recenzji.</summary>
    Correction
}

public sealed record AgentChunk(AgentChunkKind Kind, string Text);

/// <summary>
/// Agent DuDi zbudowany na Microsoft Agent Framework (<see cref="ChatClientAgent"/>), tak jak w przykładach z zajęć.
/// Śledczy prowadzi dochodzenie narzędziami (pętlę tool callingu obsługuje MAF), Skills ładuje przez <see cref="AgentSkillsProvider"/>.
/// Po odpowiedzi program weryfikuje cytaty (<see cref="GroundingValidator"/>), a Recenzent – osobny agent bez narzędzi –
/// sprawdza raport (zasada czterech oczu). Uwagi wracają do Śledczego, który poprawia odpowiedź w tej samej rozmowie.
/// </summary>
public sealed class DuDiAgent
{
    private readonly AIAgent investigator;
    private readonly AIAgent? reviewer;
    private readonly ReviewMode reviewMode;
    private readonly ContextInjector? contextInjector;
    private readonly CaseStore? caseStore;
    private readonly Func<CancellationToken, Task<EvidenceSnapshot>>? evidence;
    private readonly KnowledgeBase? knowledge;
    private AgentSession? session;

    public DuDiAgent(
        IChatClient chatClient,
        ChatOptions chatOptions,
        string instructions,
        ContextInjector? contextInjector = null,
        IEnumerable<AIContextProvider>? contextProviders = null,
        ReviewMode reviewMode = ReviewMode.Off,
        CaseStore? caseStore = null,
        KnowledgeBase? knowledge = null,
        Func<CancellationToken, Task<EvidenceSnapshot>>? evidence = null)
    {
        chatOptions.Instructions = instructions;

        investigator = new ChatClientAgent(chatClient, new ChatClientAgentOptions
        {
            Name = "Sledczy",
            Description = "Prowadzi dochodzenie w rejestrach i pisze raport ryzyka.",
            ChatOptions = chatOptions,
            AIContextProviders = contextProviders?.ToList()
        });

        this.evidence = evidence ?? (caseStore is null ? null : _ => Task.FromResult(EvidenceSnapshot.From(caseStore)));
        this.reviewMode = this.evidence is null || knowledge is null ? ReviewMode.Off : reviewMode;

        if (this.reviewMode != ReviewMode.Off)
        {
            reviewer = new ChatClientAgent(chatClient, new ChatClientAgentOptions
            {
                Name = "Recenzent",
                Description = "Sprawdza raport Śledczego względem dowodów z teczki.",
                ChatOptions = new ChatOptions { Instructions = SystemPrompt.Reviewer(), Temperature = 0f }
            });
        }

        this.contextInjector = contextInjector;
        this.caseStore = caseStore;
        this.knowledge = knowledge;
    }

    public AIAgent Investigator => investigator;

    /// <summary>Nowa rozmowa: nowa sesja agenta i pusta szafa z teczkami.</summary>
    public void Reset()
    {
        session = null;
        caseStore?.Clear();
    }

    /// <summary>Wysyła wiadomość i strumieniuje odpowiedź (a po niej ewentualną recenzję i poprawkę).</summary>
    public async IAsyncEnumerable<AgentChunk> AskStreamingAsync(string userMessage, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        session ??= await investigator.CreateSessionAsync(cancellationToken);

        var content = contextInjector is null
            ? userMessage
            : await contextInjector.EnrichAsync(userMessage, cancellationToken);

        var draft = new StringBuilder();

        await foreach (var update in investigator.RunStreamingAsync(content, session, cancellationToken: cancellationToken))
        {
            if (string.IsNullOrEmpty(update.Text))
                continue;

            draft.Append(update.Text);
            yield return new AgentChunk(AgentChunkKind.Answer, update.Text);
        }

        if (reviewMode == ReviewMode.Off || evidence is null || knowledge is null)
            yield break;

        var snapshot = await evidence(cancellationToken);

        if (snapshot.Cases.Count == 0)
            yield break;

        var issues = GroundingValidator.Validate(draft.ToString(), snapshot, knowledge);
        var notes = issues.ToList();

        if (reviewer is not null && (reviewMode == ReviewMode.Always || issues.Count > 0))
        {
            var verdict = await reviewer.RunAsync(BuildReviewRequest(draft.ToString(), issues, snapshot), cancellationToken: cancellationToken);
            var text = verdict.Text.Trim();

            if (!text.Equals("OK", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("OK", StringComparison.Ordinal))
                notes.Add(text);
        }

        if (notes.Count == 0)
            yield break;

        yield return new AgentChunk(AgentChunkKind.Review, string.Join("\n", notes.Select(n => n.StartsWith('-') ? n : $"- {n}")));

        var correction = $"""
            Recenzent i walidator cytatów zgłosili uwagi do Twojej odpowiedzi:
            {string.Join("\n", notes)}
            Popraw odpowiedź: zostaw tylko twierdzenia poparte faktami z teczki, cytuj istniejące identyfikatory i podaj werdykt dokładnie z ocen_ryzyko.
            Napisz całą poprawioną odpowiedź dla użytkownika, bez komentarza o recenzji.
            """;

        await foreach (var update in investigator.RunStreamingAsync(correction, session, cancellationToken: cancellationToken))
        {
            if (!string.IsNullOrEmpty(update.Text))
                yield return new AgentChunk(AgentChunkKind.Correction, update.Text);
        }
    }

    /// <summary>Strumień samego tekstu (odpowiedź, uwagi i poprawka) – dla prostych klientów.</summary>
    public async IAsyncEnumerable<string> AskAsync(string userMessage, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        AgentChunkKind? previous = null;

        await foreach (var chunk in AskStreamingAsync(userMessage, cancellationToken))
        {
            if (chunk.Kind != previous && chunk.Kind != AgentChunkKind.Answer)
                yield return chunk.Kind == AgentChunkKind.Review ? "\n\n[Recenzent – uwagi]\n" : "\n\n[Poprawiona odpowiedź]\n";

            previous = chunk.Kind;
            yield return chunk.Text;
        }
    }

    /// <summary>Jednorazowa odpowiedź bez strumieniowania – wygodna w ewaluacji.</summary>
    public async Task<string> AskAndWaitAsync(string userMessage, CancellationToken cancellationToken = default)
    {
        var text = new StringBuilder();

        await foreach (var chunk in AskAsync(userMessage, cancellationToken))
            text.Append(chunk);

        return text.ToString();
    }

    private static string BuildReviewRequest(string draft, IReadOnlyList<string> issues, EvidenceSnapshot snapshot)
    {
        var sb = new StringBuilder("PROJEKT ODPOWIEDZI ŚLEDCZEGO:\n").AppendLine(draft).AppendLine().AppendLine("TECZKI SPRAW:");

        foreach (var c in snapshot.Cases)
        {
            sb.AppendLine($"Sprawa {c.Id} ({c.Company ?? c.Nip}), werdykt programu: {c.Verdict ?? "nie wyliczono"}");

            foreach (var e in c.Evidence)
                sb.AppendLine(e);
        }

        sb.AppendLine().AppendLine("UWAGI WYKRYTE AUTOMATYCZNIE:");
        sb.AppendLine(issues.Count == 0 ? "brak" : string.Join("\n", issues.Select(i => $"- {i}")));
        return sb.ToString();
    }
}
