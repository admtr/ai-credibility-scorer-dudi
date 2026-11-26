using DuDi.Core.Verification;

namespace DuDi.Core.Investigation;

/// <summary>Limity dochodzenia. Model decyduje, co sprawdzić, ale aplikacja kontroluje liczbę wywołań i warunki zakończenia.</summary>
public sealed class InvestigationLimits
{
    public const string SectionName = "Investigation";

    /// <summary>Maksymalna liczba wywołań narzędzi rejestrów w jednej sprawie.</summary>
    public int MaxToolCalls { get; set; } = 15;

    /// <summary>Maksymalna głębokość w grafie powiązań (0 = kontrahent).</summary>
    public int MaxRelationDepth { get; set; } = 2;

    /// <summary>Ile firm powiązanych agent może otworzyć z jednej sprawy bez zgody użytkownika.</summary>
    public int RelatedCompaniesWithoutConsent { get; set; } = 3;

    /// <summary>Próg kwoty (zł brutto), od którego płatność wymaga co najmniej standardowej weryfikacji (art. 117ba Ordynacji, art. 15d CIT).</summary>
    public decimal PaymentThreshold { get; set; } = 15_000m;
}

/// <summary>
/// Obowiązkowe minimum dochodzenia – pilnowane w kodzie, nie w prompcie.
/// Agent może sprawdzić więcej, ale nie dostanie werdyktu, dopóki nie spróbuje sprawdzić punktów obowiązkowych.
/// „Spróbował” oznacza, że źródło zostało odpytane – jeśli nie odpowiedziało, punkt trafia do raportu jako NIE SPRAWDZONO.
/// </summary>
public static class InvestigationPolicy
{
    public static DueDiligenceLevel EffectiveLevel(DueDiligenceLevel requested, decimal? amount, InvestigationLimits limits) =>
        requested == DueDiligenceLevel.Quick && amount >= limits.PaymentThreshold ? DueDiligenceLevel.Standard : requested;

    /// <summary>Lista brakujących obowiązkowych kroków (pusta = można wyliczyć werdykt).</summary>
    public static IReadOnlyList<string> MissingMandatory(InvestigationCase c)
    {
        var missing = new List<string>();

        if (c.Vat is null)
        {
            missing.Add("biala_lista – Biała lista VAT jest obowiązkowa w każdej sprawie");
            return missing;
        }

        if (c.InvoiceAccount is not null && c.Account is null)
            missing.Add("biala_lista – sprawdzenie rachunku z faktury");

        // Firma nieznana w Białej liście i bez KRS – dalszych rejestrów nie da się sensownie odpytać.
        if (c.Vat.Status != CheckStatus.Ok && c.Vat.Status != CheckStatus.Unavailable)
            return missing;

        if (c.Level == DueDiligenceLevel.Quick)
            return missing;

        if (c.Vat.Value?.KrsNumber is { Length: > 0 } && c.Krs is null)
            missing.Add("krs_odpis – firma ma numer KRS");

        if (c.Krs?.Status == CheckStatus.Ok && c.BeneficialOwners is null)
            missing.Add("crbr_beneficjenci – spółka z KRS ma obowiązek zgłoszenia do CRBR");

        var namesToScreen = new List<string>();

        if (c.CompanyName is { } name)
            namesToScreen.Add(name);

        namesToScreen.AddRange(c.KnownPeople);

        var unscreened = namesToScreen.Where(n => !c.Sanctions.ContainsKey(NameMatcher.Normalize(n))).ToList();

        if (unscreened.Count > 0)
            missing.Add($"sankcje – niesprawdzone nazwy: {string.Join(", ", unscreened)}");

        if (c.Level == DueDiligenceLevel.Enhanced && c.Krs?.Value is { } krs)
        {
            var unchecked_ = krs.Board.Where(m => !m.IsMasked && !c.PersonLinks.ContainsKey(NameMatcher.Normalize(m.FullName)))
                .Select(m => m.FullName).ToList();

            if (unchecked_.Count > 0)
                missing.Add($"powiazania_osoby – kontrola wzmożona wymaga sprawdzenia całego zarządu: {string.Join(", ", unchecked_)}");
        }

        return missing;
    }

    /// <summary>Punkty nieobowiązkowe, które warto rozważyć – agent decyduje, czy je sprawdzić.</summary>
    public static IReadOnlyList<string> OptionalGaps(InvestigationCase c, CaseStore store)
    {
        var gaps = new List<string>();

        if (c.Krs?.Value is { } krs)
        {
            var unchecked_ = krs.Board.Where(m => !m.IsMasked && !c.PersonLinks.ContainsKey(NameMatcher.Normalize(m.FullName)))
                .Select(m => m.FullName).ToList();

            if (unchecked_.Count > 0)
                gaps.Add($"nie sprawdzono powiązań osobowych: {string.Join(", ", unchecked_)}");

            if (krs.Board.Count > 0 && krs.Board.All(m => m.IsMasked))
                gaps.Add("dane zarządu w publicznym KRS są zamaskowane – powiązań i sankcji dla osób nie da się sprawdzić automatycznie");
        }

        foreach (var (_, (_, check)) in c.PersonLinks)
        {
            foreach (var link in check.Value?.Links ?? [])
            {
                if (link.Nip == c.Nip)
                    continue;

                if (store.LatestVerdict(link.Nip) is null)
                    gaps.Add($"niezbadana firma powiązana: {link.CompanyName} (NIP {link.Nip.ToDisplayString()}, przez: {link.PersonName})");
            }
        }

        return gaps.Distinct().ToList();
    }
}
