using DuDi.Core.Registry;
using DuDi.Core.Risk;
using DuDi.Core.Verification;

namespace DuDi.Core.Investigation;

/// <summary>Poziom kontroli kontrahenta (podejście oparte na ryzyku, jak środki bezpieczeństwa finansowego w AML).</summary>
public enum DueDiligenceLevel
{
    /// <summary>Szybka kontrola płatności: Biała lista i rachunek. Dla drobnych płatności stałym kontrahentom.</summary>
    Quick,

    /// <summary>Standardowa weryfikacja: Biała lista, KRS, CRBR, sankcje (firma, zarząd, beneficjenci).</summary>
    Standard,

    /// <summary>Wzmożona weryfikacja: standard + powiązania osobowe wszystkich członków zarządu.</summary>
    Enhanced
}

/// <summary>Pojedynczy fakt w teczce sprawy. Agent cytuje go po identyfikatorze (np. <c>[F3]</c>), a kod sprawdza cytaty.</summary>
public sealed record Evidence(string Id, string CaseId, string Source, DateOnly CheckedOn, string Statement)
{
    public string ToLine() => $"[{Id}] {Statement} ({Source}, {CheckedOn:yyyy-MM-dd})";
}

/// <summary>
/// Teczka sprawy (working state agenta): fakty zebrane w dochodzeniu wraz z pochodzeniem.
/// Agent decyduje, które rejestry odpytać; teczka pamięta, co już sprawdzono, a <see cref="InvestigationPolicy"/> pilnuje minimum.
/// </summary>
public sealed class InvestigationCase
{
    private readonly List<Evidence> evidence = [];

    internal InvestigationCase(string id, Nip nip, DateOnly today, DueDiligenceLevel level,
        BankAccountNumber? invoiceAccount, decimal? amount, string? parentCaseId, int depth)
    {
        Id = id;
        Nip = nip;
        Today = today;
        Level = level;
        InvoiceAccount = invoiceAccount;
        Amount = amount;
        ParentCaseId = parentCaseId;
        Depth = depth;
    }

    public string Id { get; }
    public Nip Nip { get; }
    public DateOnly Today { get; }
    public DueDiligenceLevel Level { get; internal set; }
    public BankAccountNumber? InvoiceAccount { get; }
    public decimal? Amount { get; }
    public string? ParentCaseId { get; }

    /// <summary>Głębokość w grafie powiązań: 0 = kontrahent, 1 = firma powiązana z kontrahentem, …</summary>
    public int Depth { get; }

    public int ToolCalls { get; internal set; }

    public SourceCheck<VatSubject>? Vat { get; internal set; }
    public SourceCheck<AccountCheck>? Account { get; internal set; }
    public SourceCheck<KrsEntry>? Krs { get; internal set; }
    public SourceCheck<BeneficialOwnersInfo>? BeneficialOwners { get; internal set; }

    /// <summary>Sprawdzenia list sankcyjnych, klucz: znormalizowana nazwa.</summary>
    public Dictionary<string, (string Name, SourceCheck<SanctionsCheck> Check)> Sanctions { get; } = new(StringComparer.Ordinal);

    /// <summary>Wyszukania powiązań osobowych, klucz: znormalizowane imię i nazwisko.</summary>
    public Dictionary<string, (string Name, SourceCheck<RelationsLookup> Check)> PersonLinks { get; } = new(StringComparer.Ordinal);

    /// <summary>Sprawy firm powiązanych otwarte z tej sprawy.</summary>
    public List<string> RelatedCaseIds { get; } = [];

    public RiskReport? LastAssessment { get; internal set; }

    public IReadOnlyList<Evidence> Evidence => evidence;

    public string? CompanyName => Vat?.Value?.Name ?? Krs?.Value?.Name;

    /// <summary>Osoby, które da się porównać z listami (bez zamaskowanych danych z publicznego KRS).</summary>
    public IReadOnlyList<string> KnownPeople =>
        (Krs?.Value?.Board.Where(m => !m.IsMasked).Select(m => m.FullName) ?? [])
        .Concat(BeneficialOwners?.Value?.Owners.Select(o => o.FullName) ?? [])
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    internal void AddEvidence(Evidence item) => evidence.Add(item);
}

/// <summary>Wynik wyszukania powiązań jednej osoby.</summary>
public sealed record RelationsLookup(IReadOnlyList<CompanyLink> Links);
