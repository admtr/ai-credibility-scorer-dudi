using System.Text.RegularExpressions;
using DuDi.Knowledge;

namespace DuDi.Agent;

/// <summary>
/// Sprawdza w kodzie, czy odpowiedź modelu jest ugruntowana w teczce sprawy:
/// każdy cytowany fakt [F#] i przepis [P:id] istnieje, a podany werdykt zgadza się z wyliczonym przez program.
/// Halucynacja staje się mierzalnym błędem, który system sam wyłapuje (a ewaluacja może zliczać).
/// </summary>
public static partial class GroundingValidator
{
    public static IReadOnlyList<string> Validate(string answer, EvidenceSnapshot store, KnowledgeBase knowledge)
    {
        var issues = new List<string>();

        foreach (Match match in FactRegex().Matches(answer))
        {
            if (!store.HasEvidence(match.Groups[1].Value))
                issues.Add($"Cytat [{match.Groups[1].Value}] nie odpowiada żadnemu faktowi w teczce.");
        }

        foreach (Match match in LawRegex().Matches(answer))
        {
            if (knowledge.Get(match.Groups[1].Value) is null)
                issues.Add($"Przepis [P:{match.Groups[1].Value}] nie istnieje w bazie wiedzy.");
        }

        var verdictMatch = VerdictRegex().Match(answer);

        if (verdictMatch.Success)
        {
            var stated = verdictMatch.Groups[1].Value.ToUpperInvariant();
            var assessed = store.LatestRootAssessed;

            if (assessed is null)
                issues.Add("Odpowiedź podaje werdykt, ale w tej rozmowie nie wywołano ocen_ryzyko.");
            else if (!string.Equals(assessed.Verdict, stated, StringComparison.OrdinalIgnoreCase))
                issues.Add($"Werdykt w odpowiedzi ({stated}) różni się od wyliczonego przez program dla sprawy {assessed.Id} ({assessed.Verdict}).");

            if (!FactRegex().IsMatch(answer) && store.AnyEvidence)
                issues.Add("Raport nie cytuje żadnego faktu z teczki (brak identyfikatorów [F#]).");
        }

        return issues.Distinct().ToList();
    }

    [GeneratedRegex(@"\[(F\d+)\]")]
    private static partial Regex FactRegex();

    [GeneratedRegex(@"\[P:([A-Za-z0-9\-]+)\]")]
    private static partial Regex LawRegex();

    [GeneratedRegex(@"Werdykt:\**\s*(?:ryzyko\s+)?(NISKIE|ŚREDNIE|WYSOKIE|KRYTYCZNE)", RegexOptions.IgnoreCase)]
    private static partial Regex VerdictRegex();
}
