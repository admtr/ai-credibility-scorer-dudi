using System.Collections.Concurrent;
using DuDi.Core.Risk;

namespace DuDi.Core.Investigation;

/// <summary>
/// Magazyn teczek spraw (w pamięci). Numeruje fakty globalnie (F1, F2, …), żeby cytaty były jednoznaczne
/// także wtedy, gdy w jednej rozmowie agent bada kilka powiązanych firm.
/// </summary>
public sealed class CaseStore
{
    private readonly ConcurrentDictionary<string, InvestigationCase> cases = new(StringComparer.OrdinalIgnoreCase);
    private int caseCounter;
    private int evidenceCounter;

    public event Action<InvestigationCase>? CaseChanged;

    public IReadOnlyCollection<InvestigationCase> All => cases.Values.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    public InvestigationCase Create(Nip nip, DateOnly today, DueDiligenceLevel level,
        BankAccountNumber? account, decimal? amount, string? parentCaseId, int depth)
    {
        var id = $"S{Interlocked.Increment(ref caseCounter)}";
        var created = new InvestigationCase(id, nip, today, level, account, amount, parentCaseId, depth);
        cases[id] = created;
        CaseChanged?.Invoke(created);
        return created;
    }

    public InvestigationCase? Get(string? id) =>
        id is not null && cases.TryGetValue(id.Trim(), out var found) ? found : null;

    public Evidence AddEvidence(InvestigationCase c, string source, DateOnly checkedOn, string statement)
    {
        var item = new Evidence($"F{Interlocked.Increment(ref evidenceCounter)}", c.Id, source, checkedOn, statement);
        c.AddEvidence(item);
        CaseChanged?.Invoke(c);
        return item;
    }

    public void Touch(InvestigationCase c) => CaseChanged?.Invoke(c);

    /// <summary>Najnowszy wyliczony werdykt dla firmy (z dowolnej sprawy) – do oceny powiązań.</summary>
    public RiskLevel? LatestVerdict(Nip nip) =>
        cases.Values.Where(c => c.Nip == nip && c.LastAssessment is not null)
            .OrderByDescending(c => int.Parse(c.Id[1..]))
            .Select(c => c.LastAssessment!.Verdict)
            .FirstOrDefault();

    public Evidence? FindEvidence(string id) =>
        cases.Values.SelectMany(c => c.Evidence).FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    public void Clear()
    {
        cases.Clear();
        caseCounter = 0;
        evidenceCounter = 0;
    }
}
