using DuDi.Core.Registry;
using DuDi.Core.Risk;
using DuDi.Core.Verification;

namespace DuDi.Core.Investigation;

/// <summary>Wynik jednego kroku dochodzenia: nowe fakty w teczce, ewentualny błąd i podpowiedzi, co można sprawdzić dalej.</summary>
public sealed record StepResult(InvestigationCase? Case, IReadOnlyList<Evidence> NewEvidence, string? Error, IReadOnlyList<string> Hints)
{
    public static StepResult Fail(InvestigationCase? c, string error) => new(c, [], error, []);
}

/// <summary>Wynik oceny sprawy. Gdy brakuje obowiązkowych kroków, <see cref="Report"/> jest <c>null</c>.</summary>
public sealed record AssessmentResult(
    InvestigationCase Case,
    RiskReport? Report,
    IReadOnlyList<string> MissingMandatory,
    IReadOnlyList<string> OptionalGaps,
    IReadOnlyList<Evidence> FindingEvidence,
    string? Error = null);

/// <summary>
/// Operacje dochodzenia wywoływane przez agenta (narzędzia) – w procesie albo przez serwer MCP.
/// Każda operacja odpytuje jeden rejestr, zapisuje fakty do teczki i zwraca je z identyfikatorami.
/// Werdykt liczy wyłącznie <see cref="AssessAsync"/> (reguły <see cref="IRiskRule"/>), nigdy model.
/// </summary>
public sealed class InvestigationService(
    CaseStore store,
    IVatWhiteListSource vatSource,
    IKrsSource krsSource,
    ICrbrSource crbrSource,
    ISanctionsSource sanctionsSource,
    IPersonRelationsSource relationsSource,
    IRiskScorer riskScorer,
    InvestigationLimits limits,
    TimeProvider timeProvider)
{
    public CaseStore Store => store;
    public InvestigationLimits Limits => limits;

    public StepResult StartCase(string nipText, string? accountText, decimal? amount, DueDiligenceLevel level,
        string? parentCaseId, bool userConsent)
    {
        if (!Nip.TryParse(nipText, out var nip, out var nipError))
            return StepResult.Fail(null, $"{nipError} Nie otwarto sprawy – poproś użytkownika o poprawny NIP.");

        BankAccountNumber? account = null;

        if (!string.IsNullOrWhiteSpace(accountText))
        {
            if (!BankAccountNumber.TryParse(accountText, out var parsed, out var accountError))
                return StepResult.Fail(null, $"{accountError} Nie otwarto sprawy – poproś o poprawny numer rachunku albo otwórz sprawę bez rachunku.");

            account = parsed;
        }

        var depth = 0;
        InvestigationCase? parent = null;

        if (!string.IsNullOrWhiteSpace(parentCaseId))
        {
            parent = store.Get(parentCaseId);

            if (parent is null)
                return StepResult.Fail(null, $"Nie ma sprawy {parentCaseId}.");

            depth = parent.Depth + 1;

            if (depth > limits.MaxRelationDepth)
            {
                return StepResult.Fail(parent,
                    $"LIMIT GŁĘBOKOŚCI: powiązania sprawdzamy najwyżej {limits.MaxRelationDepth} poziomy w głąb. " +
                    "Nie otwieraj kolejnej sprawy – opisz to w raporcie jako niezbadane.");
            }

            if (parent.RelatedCaseIds.Count >= limits.RelatedCompaniesWithoutConsent && !userConsent)
            {
                return StepResult.Fail(parent,
                    $"WYMAGANA ZGODA UŻYTKOWNIKA: z tej sprawy sprawdzono już {parent.RelatedCaseIds.Count} firmy powiązane. " +
                    "Zapytaj użytkownika, czy sprawdzić kolejne, i wywołaj narzędzie ponownie z zgodaUzytkownika=true dopiero po jego zgodzie.");
            }
        }

        var effective = InvestigationPolicy.EffectiveLevel(level, amount, limits);
        var today = Today();
        var created = store.Create(nip, today, effective, account, amount, parent?.Id, depth);
        parent?.RelatedCaseIds.Add(created.Id);

        var hints = new List<string>
        {
            "Następny krok: biala_lista (obowiązkowa w każdej sprawie)."
        };

        if (effective != level)
            hints.Add($"Poziom kontroli podniesiono do {Describe(effective)}, bo kwota {amount:N0} zł przekracza próg {limits.PaymentThreshold:N0} zł.");

        hints.Add($"Obowiązkowe minimum dla poziomu {Describe(effective)}: {MandatoryDescription(effective)}.");
        hints.Add($"Budżet: {limits.MaxToolCalls} wywołań narzędzi rejestrów w tej sprawie.");

        return new StepResult(created, [], null, hints);
    }

    public async Task<StepResult> CheckWhiteListAsync(string caseId, CancellationToken ct = default)
    {
        if (Begin(caseId, out var c) is { } error)
            return error;

        c!.Vat = await CheckAsync(SourceNames.WhiteList, c.Today, () => vatSource.GetVatSubjectAsync(c.Nip, c.Today, ct), ct);
        var added = new List<Evidence>();
        var hints = new List<string>();

        switch (c.Vat.Status)
        {
            case CheckStatus.Ok:
                var v = c.Vat.Value!;
                var statement = $"Podmiot „{v.Name}” (NIP {c.Nip.ToDisplayString()}) figuruje na Białej liście VAT, status: {Describe(v.Status)}";

                if (v.RemovalDate is { } removed)
                    statement += $", wykreślony z rejestru VAT {removed:yyyy-MM-dd}{(v.RemovalBasis is not null ? $" ({v.RemovalBasis})" : "")}";

                statement += $"; numer KRS: {v.KrsNumber ?? "brak"}; REGON: {v.Regon ?? "brak"}; adres: {v.Address ?? "brak"}; " +
                             $"rachunków na liście: {v.AccountNumbers.Count}";

                if (v.RegistrationLegalDate is { } registered)
                    statement += $"; data rejestracji jako podatnik VAT: {registered:yyyy-MM-dd}";

                added.Add(store.AddEvidence(c, c.Vat.Source, c.Vat.CheckedOn, statement));

                hints.Add(v.KrsNumber is { Length: > 0 }
                    ? "Firma ma numer KRS – możesz pobrać odpis: krs_odpis."
                    : "Firma nie ma numeru KRS (np. jednoosobowa działalność) – KRS i CRBR jej nie dotyczą.");
                break;

            case CheckStatus.NotFound:
                added.Add(store.AddEvidence(c, c.Vat.Source, c.Vat.CheckedOn,
                    $"Brak podmiotu o NIP {c.Nip.ToDisplayString()} w wykazie podatników VAT (Biała lista)."));
                hints.Add("Bez wpisu na Białej liście nie znamy numeru KRS – możesz od razu wywołać ocen_ryzyko.");
                break;

            default:
                added.Add(store.AddEvidence(c, c.Vat.Source, c.Vat.CheckedOn,
                    $"NIE SPRAWDZONO: Biała lista VAT nie odpowiedziała ({c.Vat.Note})."));
                break;
        }

        if (c.InvoiceAccount is { } invoice)
        {
            c.Account = await CheckAsync<AccountCheck>(SourceNames.WhiteList, c.Today,
                async () => new AccountCheck(invoice, await vatSource.IsAccountAssignedAsync(c.Nip, invoice, c.Today, ct)), ct);
            added.Add(AccountEvidence(c, c.Account));
        }

        return new StepResult(c, added, null, hints);
    }

    public async Task<StepResult> CheckAccountAsync(string caseId, string accountText, CancellationToken ct = default)
    {
        if (!BankAccountNumber.TryParse(accountText, out var account, out var accountError))
            return StepResult.Fail(store.Get(caseId), accountError!);

        if (Begin(caseId, out var c) is { } error)
            return error;

        var check = await CheckAsync<AccountCheck>(SourceNames.WhiteList, c!.Today,
            async () => new AccountCheck(account, await vatSource.IsAccountAssignedAsync(c.Nip, account, c.Today, ct)), ct);

        // Rachunek z faktury trafia do oceny; dodatkowe rachunki są tylko faktem w teczce.
        if (c.InvoiceAccount is null || c.InvoiceAccount == account)
            c.Account = check;

        return new StepResult(c, [AccountEvidence(c, check)], null, []);
    }

    public async Task<StepResult> CheckKrsAsync(string caseId, CancellationToken ct = default)
    {
        if (store.Get(caseId) is { } existing)
        {
            if (existing.Vat is null)
                return StepResult.Fail(existing, "Najpierw wywołaj biala_lista – numer KRS bierzemy z Białej listy, nie od modelu.");

            if (existing.Vat.Value?.KrsNumber is not { Length: > 0 })
                return StepResult.Fail(existing, "Firma nie ma numeru KRS na Białej liście – KRS jej nie dotyczy.");
        }

        if (Begin(caseId, out var c) is { } error)
            return error;

        var krsNumber = c!.Vat!.Value!.KrsNumber!;
        c.Krs = await CheckAsync(SourceNames.Krs, c.Today, () => krsSource.GetKrsEntryAsync(krsNumber, ct), ct);
        var hints = new List<string>();
        Evidence item;

        switch (c.Krs.Status)
        {
            case CheckStatus.Ok:
                var k = c.Krs.Value!;
                var board = k.Board.Count == 0
                    ? "brak danych"
                    : string.Join("; ", k.Board.Select(m => $"{m.FullName} – {m.Function.ToLowerInvariant()}"));
                var filings = k.FinancialStatements.Count == 0
                    ? "brak"
                    : string.Join(", ", k.FinancialStatements.Select(f => f.FiscalYear).Order());

                item = store.AddEvidence(c, c.Krs.Source, c.Krs.CheckedOn,
                    $"Odpis KRS {k.KrsNumber}: „{k.Name}”, forma prawna: {k.LegalForm?.ToLowerInvariant() ?? "brak"}, " +
                    $"wpis do rejestru: {(k.RegisteredOn is { } r ? r.ToString("yyyy-MM-dd") : "brak")}; zarząd: {board}; " +
                    $"sprawozdania finansowe złożone za lata: {filings}; " +
                    $"upadłość: {(k.Bankruptcy is { } b ? $"TAK, ogłoszona {b.DeclaredOn:yyyy-MM-dd} ({b.Court} {b.CaseNumber})".Trim() : "brak wzmianki")}; " +
                    $"likwidacja: {(k.InLiquidation ? "TAK" : "brak wzmianki")}.");

                var unmasked = k.Board.Where(m => !m.IsMasked).Select(m => m.FullName).ToList();

                if (unmasked.Count > 0)
                    hints.Add($"Możesz sprawdzić powiązania osób z zarządu (powiazania_osoby): {string.Join(", ", unmasked)}.");
                else if (k.Board.Count > 0)
                    hints.Add("Publiczny KRS maskuje imiona i nazwiska – powiązań i sankcji dla osób nie da się sprawdzić automatycznie.");

                hints.Add("Spółka z KRS: obowiązkowo crbr_beneficjenci i sankcje.");
                break;

            case CheckStatus.NotFound:
                item = store.AddEvidence(c, c.Krs.Source, c.Krs.CheckedOn,
                    $"Brak wpisu w KRS dla numeru {krsNumber} podanego na Białej liście.");
                break;

            default:
                item = store.AddEvidence(c, c.Krs.Source, c.Krs.CheckedOn, $"NIE SPRAWDZONO: KRS nie odpowiedział ({c.Krs.Note}).");
                break;
        }

        return new StepResult(c, [item], null, hints);
    }

    public async Task<StepResult> CheckBeneficialOwnersAsync(string caseId, CancellationToken ct = default)
    {
        if (Begin(caseId, out var c) is { } error)
            return error;

        c!.BeneficialOwners = await CheckAsync(SourceNames.Crbr, c.Today, () => crbrSource.GetBeneficialOwnersAsync(c.Nip, ct), ct);

        var statement = c.BeneficialOwners.Status switch
        {
            CheckStatus.Ok => "Beneficjenci rzeczywiści zgłoszeni w CRBR: " + string.Join("; ", c.BeneficialOwners.Value!.Owners.Select(o =>
                $"{o.FullName}{(o.Ownership is not null ? $" – {o.Ownership}" : "")}{(o.Citizenship is not null ? $", obywatelstwo {o.Citizenship.ToLowerInvariant()}" : "")}")),
            CheckStatus.NotFound => "Brak zgłoszenia beneficjentów rzeczywistych w CRBR.",
            _ => $"NIE SPRAWDZONO: CRBR – {c.BeneficialOwners.Note}. Sprawdź ręcznie: https://crbr.podatki.gov.pl"
        };

        var hints = c.BeneficialOwners.Status == CheckStatus.Ok
            ? new List<string> { "Beneficjentów trzeba sprawdzić na liście sankcyjnej (sankcje)." }
            : [];

        return new StepResult(c, [store.AddEvidence(c, c.BeneficialOwners.Source, c.BeneficialOwners.CheckedOn, statement)], null, hints);
    }

    /// <param name="names">Nazwy do sprawdzenia. Puste = firma i wszystkie znane osoby, których jeszcze nie sprawdzono.</param>
    public async Task<StepResult> CheckSanctionsAsync(string caseId, IReadOnlyList<string>? names, CancellationToken ct = default)
    {
        if (store.Get(caseId) is { Vat: null } early)
            return StepResult.Fail(early, "Najpierw wywołaj biala_lista – nie znamy jeszcze nazwy firmy.");

        if (Begin(caseId, out var c) is { } error)
            return error;

        var toCheck = names is { Count: > 0 }
            ? names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList()
            : new[] { c!.CompanyName }.OfType<string>().Concat(c.KnownPeople)
                .Where(n => !c.Sanctions.ContainsKey(NameMatcher.Normalize(n))).ToList();

        if (toCheck.Count == 0)
            return new StepResult(c, [], null, ["Wszystkie znane nazwy są już sprawdzone na liście sankcyjnej."]);

        var added = new List<Evidence>();

        foreach (var name in toCheck.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var check = await CheckAsync<SanctionsCheck>(SourceNames.Sanctions, c!.Today,
                async () => new SanctionsCheck([name], await sanctionsSource.CheckSanctionsAsync(name, ct)), ct);
            c.Sanctions[NameMatcher.Normalize(name)] = (name, check);

            var statement = check.Status switch
            {
                CheckStatus.Ok when check.Value!.Hits.Count > 0 =>
                    $"TRAFIENIE na liście sankcyjnej dla „{name}”: " + string.Join("; ", check.Value.Hits.Select(h =>
                        $"„{h.ListedName}”{(h.Programme is not null ? $" (program: {h.Programme})" : "")}{(h.Reference is not null ? $", ref. {h.Reference}" : "")}")),
                CheckStatus.Ok => $"Brak trafień na liście sankcyjnej dla „{name}”.",
                _ => $"NIE SPRAWDZONO: lista sankcyjna dla „{name}” – {check.Note}."
            };

            added.Add(store.AddEvidence(c, check.Source, check.CheckedOn, statement));
        }

        return new StepResult(c, added, null,
            ["Dopasowanie nazw ignoruje wielkość liter, diakrytyki i kolejność słów, ale nie transliterację – przy nazwiskach obcego pochodzenia możesz sprawdzić warianty pisowni."]);
    }

    public async Task<StepResult> FindPersonLinksAsync(string caseId, string fullName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2)
            return StepResult.Fail(store.Get(caseId), "Podaj imię i nazwisko osoby (co najmniej dwa słowa).");

        if (Begin(caseId, out var c) is { } error)
            return error;

        var check = await CheckAsync(SourceNames.Relations, c!.Today, async () =>
            new RelationsLookup(await relationsSource.FindCompaniesByPersonAsync(fullName, ct)), ct);
        c.PersonLinks[NameMatcher.Normalize(fullName)] = (fullName, check);

        var hints = new List<string>();
        string statement;

        if (check.Status != CheckStatus.Ok)
        {
            statement = $"NIE SPRAWDZONO: powiązania osoby „{fullName}” – {check.Note}.";
        }
        else
        {
            var others = check.Value!.Links.Where(l => l.Nip != c.Nip).ToList();

            if (others.Count == 0)
            {
                statement = $"Osoba „{fullName}” nie zasiada w zarządach innych firm (wyszukiwanie dokładne, bez odmiany nazwiska).";
            }
            else
            {
                statement = $"Osoba „{fullName}” zasiada też w zarządach: " + string.Join("; ", others.Select(l =>
                    $"{l.CompanyName}, NIP {l.Nip.ToDisplayString()} ({l.Role.ToLowerInvariant()})"));

                if (c.Depth + 1 <= limits.MaxRelationDepth)
                {
                    hints.Add($"Aby ocenić powiązaną firmę, otwórz dla niej sprawę: rozpocznij_sprawe(nip, sprawaNadrzedna=\"{c.Id}\"), " +
                              "przeprowadź na niej co najmniej biala_lista i krs_odpis, wywołaj ocen_ryzyko, a potem ponownie ocen_ryzyko tej sprawy.");
                }
                else
                {
                    hints.Add("Osiągnięto limit głębokości powiązań – tych firm już nie badaj, wymień je w raporcie.");
                }

                if (others.Count > limits.RelatedCompaniesWithoutConsent - c.RelatedCaseIds.Count)
                    hints.Add($"Powiązanych firm jest więcej niż {limits.RelatedCompaniesWithoutConsent} – przed sprawdzeniem wszystkich zapytaj użytkownika.");
            }
        }

        return new StepResult(c, [store.AddEvidence(c, check.Source, check.CheckedOn, statement)], null, hints);
    }

    public Task<AssessmentResult> AssessAsync(string caseId, CancellationToken ct = default)
    {
        var c = store.Get(caseId);

        if (c is null)
            throw new KeyNotFoundException($"Nie ma sprawy {caseId}.");

        var missing = InvestigationPolicy.MissingMandatory(c);

        if (missing.Count > 0)
            return Task.FromResult(new AssessmentResult(c, null, missing, InvestigationPolicy.OptionalGaps(c, store), []));

        var report = riskScorer.Score(BuildProfile(c));
        c.LastAssessment = report;

        var findingEvidence = new List<Evidence>();

        foreach (var finding in report.Findings)
        {
            var statement = $"USTALENIE (waga {finding.Severity.ToPolishWeight()}): {finding.Description} Zalecenie: {finding.Advice}";
            findingEvidence.Add(c.Evidence.FirstOrDefault(e => e.Statement == statement)
                ?? store.AddEvidence(c, finding.Source, finding.CheckedOn, statement));
        }

        store.Touch(c);
        return Task.FromResult(new AssessmentResult(c, report, [], InvestigationPolicy.OptionalGaps(c, store), findingEvidence));
    }

    public CompanyProfile BuildProfile(InvestigationCase c)
    {
        var quickNote = "poza zakresem szybkiej kontroli płatności";
        var skipped = c.Level == DueDiligenceLevel.Quick ? quickNote : "agent nie odpytał tego rejestru";

        var krs = c.Krs ?? (c.Vat?.Value?.KrsNumber is { Length: > 0 }
            ? NotApplicable<KrsEntry>(SourceNames.Krs, c.Today, skipped)
            : NotApplicable<KrsEntry>(SourceNames.Krs, c.Today,
                c.Vat?.Status == CheckStatus.Unavailable
                    ? "nie ustalono numeru KRS, bo Biała lista VAT nie odpowiedziała"
                    : "podmiot nie ma numeru KRS na Białej liście (np. jednoosobowa działalność) – KRS nie dotyczy"));

        if (c.Krs is null && c.Vat?.Status == CheckStatus.Unavailable)
            krs = new SourceCheck<KrsEntry>(SourceNames.Krs, c.Today, CheckStatus.Unavailable, Note: "nie ustalono numeru KRS, bo Biała lista VAT nie odpowiedziała");

        var owners = c.BeneficialOwners ?? NotApplicable<BeneficialOwnersInfo>(SourceNames.Crbr, c.Today,
            krs.Status == CheckStatus.Ok ? skipped : "CRBR dotyczy spółek wpisanych do KRS");

        return new CompanyProfile(
            c.Nip, c.CompanyName, c.Today,
            c.Vat ?? new SourceCheck<VatSubject>(SourceNames.WhiteList, c.Today, CheckStatus.Unavailable, Note: "nie odpytano"),
            c.Account,
            krs,
            owners,
            AggregateSanctions(c),
            AggregateRelations(c));
    }

    private SourceCheck<SanctionsCheck> AggregateSanctions(InvestigationCase c)
    {
        if (c.Sanctions.Count == 0)
            return NotApplicable<SanctionsCheck>(SourceNames.Sanctions, c.Today, null);

        var checks = c.Sanctions.Values.ToList();
        var unavailable = checks.FirstOrDefault(x => x.Check.Status == CheckStatus.Unavailable);

        if (unavailable.Check is not null)
            return new SourceCheck<SanctionsCheck>(SourceNames.Sanctions, c.Today, CheckStatus.Unavailable, Note: unavailable.Check.Note);

        return new SourceCheck<SanctionsCheck>(SourceNames.Sanctions, c.Today, CheckStatus.Ok, new SanctionsCheck(
            checks.Select(x => x.Name).ToList(),
            checks.SelectMany(x => x.Check.Value!.Hits).ToList()));
    }

    private SourceCheck<RelationsCheck> AggregateRelations(InvestigationCase c)
    {
        if (c.PersonLinks.Count == 0)
            return NotApplicable<RelationsCheck>(SourceNames.Relations, c.Today, null);

        var lookups = c.PersonLinks.Values.ToList();
        var unavailable = lookups.FirstOrDefault(x => x.Check.Status == CheckStatus.Unavailable);

        if (unavailable.Check is not null)
            return new SourceCheck<RelationsCheck>(SourceNames.Relations, c.Today, CheckStatus.Unavailable, Note: unavailable.Check.Note);

        var related = lookups
            .SelectMany(x => x.Check.Value?.Links ?? [])
            .Where(l => l.Nip != c.Nip)
            .DistinctBy(l => (l.Nip, NameMatcher.Normalize(l.PersonName)))
            .Select(l => new RelatedCompany(l, store.LatestVerdict(l.Nip)))
            .ToList();

        return new SourceCheck<RelationsCheck>(SourceNames.Relations, c.Today, CheckStatus.Ok, new RelationsCheck(related));
    }

    private Evidence AccountEvidence(InvestigationCase c, SourceCheck<AccountCheck> check)
    {
        var statement = check.Status != CheckStatus.Ok
            ? $"NIE SPRAWDZONO: rachunek – Biała lista VAT nie odpowiedziała ({check.Note})."
            : check.Value!.Assigned
                ? $"Rachunek {check.Value.Account.ToDisplayString()} JEST przypisany do NIP {c.Nip.ToDisplayString()} na Białej liście VAT."
                : $"Rachunek {check.Value.Account.ToDisplayString()} NIE JEST przypisany do NIP {c.Nip.ToDisplayString()} na Białej liście VAT.";

        return store.AddEvidence(c, check.Source, check.CheckedOn, statement);
    }

    /// <summary>Wspólny początek kroku: sprawa istnieje i nie przekroczyła budżetu.</summary>
    private StepResult? Begin(string caseId, out InvestigationCase? c)
    {
        c = store.Get(caseId);

        if (c is null)
            return StepResult.Fail(null, $"Nie ma sprawy {caseId}. Najpierw wywołaj rozpocznij_sprawe z NIP-em.");

        if (c.ToolCalls >= limits.MaxToolCalls)
        {
            return StepResult.Fail(c,
                $"BUDŻET WYCZERPANY: w sprawie {c.Id} wykonano już {c.ToolCalls} zapytań (limit {limits.MaxToolCalls}). " +
                "Nie odpytuj więcej rejestrów – wywołaj ocen_ryzyko i w raporcie wymień, czego nie sprawdzono.");
        }

        c.ToolCalls++;
        return null;
    }

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    private static async Task<SourceCheck<T>> CheckAsync<T>(string sourceName, DateOnly today, Func<Task<T?>> fetch, CancellationToken ct)
        where T : class
    {
        try
        {
            var value = await fetch();

            return value is null
                ? new SourceCheck<T>(sourceName, today, CheckStatus.NotFound)
                : new SourceCheck<T>(sourceName, today, CheckStatus.Ok, value);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Każdy błąd źródła to „nie udało się sprawdzić”, nigdy „wszystko OK”.
            return new SourceCheck<T>(sourceName, today, CheckStatus.Unavailable, Note: ex.Message);
        }
    }

    private static SourceCheck<T> NotApplicable<T>(string sourceName, DateOnly today, string? note) where T : class =>
        new(sourceName, today, CheckStatus.NotApplicable, Note: note);

    public static string Describe(DueDiligenceLevel level) => level switch
    {
        DueDiligenceLevel.Quick => "szybka kontrola płatności",
        DueDiligenceLevel.Standard => "standardowa weryfikacja",
        DueDiligenceLevel.Enhanced => "wzmożona weryfikacja",
        _ => level.ToString()
    };

    private static string MandatoryDescription(DueDiligenceLevel level) => level switch
    {
        DueDiligenceLevel.Quick => "Biała lista VAT (i rachunek z faktury, jeśli podano)",
        DueDiligenceLevel.Standard => "Biała lista VAT, KRS (jeśli firma ma numer KRS), CRBR (spółki), sankcje dla firmy, zarządu i beneficjentów",
        _ => "jak standard + powiązania osobowe wszystkich członków zarządu"
    };

    private static string Describe(VatStatus status) => status switch
    {
        VatStatus.Active => "czynny",
        VatStatus.Exempt => "zwolniony",
        _ => "niezarejestrowany"
    };
}
