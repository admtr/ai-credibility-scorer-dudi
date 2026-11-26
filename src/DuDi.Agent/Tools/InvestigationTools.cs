using System.ComponentModel;
using System.Text;
using DuDi.Core.Investigation;
using DuDi.Core.Risk;
using DuDi.Knowledge;
using Microsoft.Extensions.AI;

namespace DuDi.Agent.Tools;

/// <summary>Zakończone wywołanie narzędzia – do osi czasu dochodzenia w UI i do ewaluacji.</summary>
public sealed record ToolActivity(string Name, string Arguments, string Result, TimeSpan Duration);

/// <summary>
/// Narzędzia trybu agentowego: osobne dla każdego rejestru, działające na teczce sprawy.
/// Model decyduje, co i w jakiej kolejności sprawdzić; kod pilnuje minimum, budżetu i liczy werdykt.
/// Te same funkcje są udostępniane w procesie (tool calling) i przez serwer MCP <c>rejestry-pl</c>.
/// </summary>
public sealed class InvestigationTools(InvestigationService investigation, KnowledgeBase knowledge, ContextBuilder contextBuilder)
{
    public const string StartCaseName = "rozpocznij_sprawe";
    public const string WhiteListName = "biala_lista";
    public const string AccountName = "rachunek_sprawdz";
    public const string KrsName = "krs_odpis";
    public const string CrbrName = "crbr_beneficjenci";
    public const string SanctionsName = "sankcje";
    public const string PersonLinksName = "powiazania_osoby";
    public const string AssessName = "ocen_ryzyko";
    public const string LawSearchName = "szukaj_przepisu";

    public event Action<ToolInvocation>? Invoked;
    public event Action<ToolActivity>? Completed;

    public InvestigationService Investigation => investigation;

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(StartCaseAsync, StartCaseName, """
            Otwiera teczkę sprawy dla firmy o podanym NIP-ie i zwraca jej identyfikator (np. S1) oraz obowiązkowe minimum.
            Wywołaj jako pierwsze przy każdej nowej firmie. Poziom kontroli: szybki (płatność stałemu kontrahentowi poniżej 15 000 zł),
            standard (domyślnie: nowy kontrahent albo kwota od 15 000 zł), wzmozony (duży lub długi kontrakt, sygnały ostrzegawcze).
            Dla firmy powiązanej podaj sprawaNadrzedna.
            """),
        AIFunctionFactory.Create(WhiteListAsync, WhiteListName,
            "Biała lista VAT (MF): status VAT, nazwa, numer KRS, REGON, adres, liczba rachunków; sprawdza też rachunek z faktury podany przy otwarciu sprawy. Obowiązkowa w każdej sprawie."),
        AIFunctionFactory.Create(AccountAsync, AccountName,
            "Biała lista VAT: czy podany numer rachunku jest przypisany do firmy z tej sprawy. Używaj, gdy użytkownik poda rachunek po otwarciu sprawy."),
        AIFunctionFactory.Create(KrsAsync, KrsName,
            "Odpis aktualny KRS (MS) – numer KRS bierze z Białej listy: forma prawna, data wpisu, zarząd, złożone sprawozdania finansowe, upadłość, likwidacja. Wymaga wcześniejszego biala_lista."),
        AIFunctionFactory.Create(CrbrAsync, CrbrName,
            "CRBR (MF): beneficjenci rzeczywiści spółki. Obowiązkowe dla spółek z KRS w standardowej i wzmożonej weryfikacji."),
        AIFunctionFactory.Create(SanctionsAsync, SanctionsName, """
            Skonsolidowana lista sankcyjna UE. Bez parametru nazwy sprawdza firmę i wszystkie znane osoby (zarząd, beneficjenci), których jeszcze nie sprawdzono.
            Możesz podać własne nazwy, np. warianty transliteracji nazwiska obcego pochodzenia.
            """),
        AIFunctionFactory.Create(PersonLinksAsync, PersonLinksName,
            "Firmy, w których zarządzie zasiada dana osoba (KRS). Używaj, gdy chcesz sprawdzić powiązania członka zarządu lub beneficjenta."),
        AIFunctionFactory.Create(AssessAsync, AssessName, """
            Wylicza werdykt ryzyka regułami programu na podstawie faktów z teczki. Gdy brakuje obowiązkowych kroków, zwraca ich listę zamiast werdyktu.
            Zwraca też ustalenia z identyfikatorami faktów, podstawę prawną i luki, które warto rozważyć. Wywołaj przed odpowiedzią o ryzyku.
            """),
        AIFunctionFactory.Create(LawSearchAsync, LawSearchName,
            "Wyszukuje w bazie przepisów i procedur (Biała lista, Ordynacja podatkowa, CIT, VAT, KRS, Prawo upadłościowe, AML/CRBR, sankcje). Używaj przy pytaniach o skutki prawne i obowiązki.")
    ];

    public Task<string> StartCaseAsync(
        [Description("NIP firmy: 10 cyfr, mogą być myślniki.")] string nip,
        [Description("Poziom kontroli: szybki, standard albo wzmozony.")] string poziom = "standard",
        [Description("Numer rachunku z faktury (26 cyfr). Tylko jeśli użytkownik go podał.")] string? numerRachunku = null,
        [Description("Kwota płatności brutto w zł. Tylko jeśli użytkownik ją podał.")] decimal? kwotaBrutto = null,
        [Description("Identyfikator sprawy, z której wynika ta firma (dla firmy powiązanej).")] string? sprawaNadrzedna = null,
        [Description("Ustaw true tylko wtedy, gdy użytkownik wprost zgodził się na sprawdzanie kolejnych firm powiązanych.")] bool zgodaUzytkownika = false) =>
        RunAsync(StartCaseName, $"nip: {nip}, poziom: {poziom}{Opt("rachunek", numerRachunku)}{Opt("kwota", kwotaBrutto)}{Opt("nadrzędna", sprawaNadrzedna)}", () =>
        {
            var result = investigation.StartCase(nip, numerRachunku, kwotaBrutto, ParseLevel(poziom), sprawaNadrzedna, zgodaUzytkownika);
            return Task.FromResult(Format(result));
        });

    public Task<string> WhiteListAsync([Description("Identyfikator sprawy, np. S1.")] string sprawaId, CancellationToken cancellationToken = default) =>
        RunAsync(WhiteListName, $"sprawa: {sprawaId}", async () => Format(await investigation.CheckWhiteListAsync(sprawaId, cancellationToken)));

    public Task<string> AccountAsync(
        [Description("Identyfikator sprawy, np. S1.")] string sprawaId,
        [Description("Numer rachunku (26 cyfr, może zawierać spacje i prefiks PL).")] string numerRachunku,
        CancellationToken cancellationToken = default) =>
        RunAsync(AccountName, $"sprawa: {sprawaId}, rachunek: {numerRachunku}",
            async () => Format(await investigation.CheckAccountAsync(sprawaId, numerRachunku, cancellationToken)));

    public Task<string> KrsAsync([Description("Identyfikator sprawy, np. S1.")] string sprawaId, CancellationToken cancellationToken = default) =>
        RunAsync(KrsName, $"sprawa: {sprawaId}", async () => Format(await investigation.CheckKrsAsync(sprawaId, cancellationToken)));

    public Task<string> CrbrAsync([Description("Identyfikator sprawy, np. S1.")] string sprawaId, CancellationToken cancellationToken = default) =>
        RunAsync(CrbrName, $"sprawa: {sprawaId}", async () => Format(await investigation.CheckBeneficialOwnersAsync(sprawaId, cancellationToken)));

    public Task<string> SanctionsAsync(
        [Description("Identyfikator sprawy, np. S1.")] string sprawaId,
        [Description("Opcjonalnie: nazwy firm lub osób do sprawdzenia. Puste = firma i wszystkie znane osoby.")] string[]? nazwy = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(SanctionsName, $"sprawa: {sprawaId}{(nazwy is { Length: > 0 } ? $", nazwy: {string.Join("; ", nazwy)}" : "")}",
            async () => Format(await investigation.CheckSanctionsAsync(sprawaId, nazwy, cancellationToken)));

    public Task<string> PersonLinksAsync(
        [Description("Identyfikator sprawy, np. S1.")] string sprawaId,
        [Description("Imię i nazwisko osoby, np. Jan Kowalski.")] string imieINazwisko,
        CancellationToken cancellationToken = default) =>
        RunAsync(PersonLinksName, $"sprawa: {sprawaId}, osoba: {imieINazwisko}",
            async () => Format(await investigation.FindPersonLinksAsync(sprawaId, imieINazwisko, cancellationToken)));

    public Task<string> AssessAsync([Description("Identyfikator sprawy, np. S1.")] string sprawaId, CancellationToken cancellationToken = default) =>
        RunAsync(AssessName, $"sprawa: {sprawaId}", async () =>
        {
            if (investigation.Store.Get(sprawaId) is null)
                return $"BŁĄD: nie ma sprawy {sprawaId}. Najpierw wywołaj {StartCaseName}.";

            return FormatAssessment(await investigation.AssessAsync(sprawaId, cancellationToken));
        });

    public Task<string> LawSearchAsync(
        [Description("Pytanie lub słowa kluczowe, np. „zapłata na rachunek spoza białej listy skutki”.")] string pytanie,
        CancellationToken cancellationToken = default) =>
        RunAsync(LawSearchName, $"pytanie: {pytanie}", async () =>
        {
            var hits = await knowledge.SearchAsync(pytanie, 4, cancellationToken);

            if (hits.Count == 0)
                return "Nie znaleziono pasujących przepisów w bazie wiedzy. Powiedz użytkownikowi, że tego nie wiesz, i zaproponuj konsultację z księgowym lub prawnikiem.";

            var sb = new StringBuilder("<przepisy>\nFragmenty bazy wiedzy (streszczenia, nie tekst urzędowy). Cytuj je identyfikatorem [P:…] i podaj link.\n");

            foreach (var hit in hits)
                sb.AppendLine($"[P:{hit.Chunk.Id}] {hit.Chunk.Title} – {hit.Chunk.Citation}\n{hit.Chunk.Text}\nŹródło: {hit.Chunk.Url ?? "brak"}\n");

            return sb.Append("</przepisy>").ToString();
        });

    private async Task<string> RunAsync(string name, string arguments, Func<Task<string>> action)
    {
        Invoked?.Invoke(new ToolInvocation(name, arguments));
        var started = DateTime.UtcNow;
        string result;

        try
        {
            result = await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Narzędzie nie rzuca wyjątków do modelu – błąd wraca jako czytelny tekst.
            result = $"BŁĄD narzędzia {name}: {ex.Message}";
        }

        Completed?.Invoke(new ToolActivity(name, arguments, result, DateTime.UtcNow - started));
        return result;
    }

    private string Format(StepResult result)
    {
        var sb = new StringBuilder();

        if (contextBuilder.IsTestData)
            sb.AppendLine($"{ContextBuilder.TestDataMarker} Dane z symulowanej bazy – fikcyjne firmy.");

        if (result.Case is { } c)
            sb.AppendLine($"SPRAWA {c.Id}: NIP {c.Nip.ToDisplayString()}, poziom: {InvestigationService.Describe(c.Level)}, zapytania: {c.ToolCalls}/{investigation.Limits.MaxToolCalls}");

        if (result.Error is { } error)
        {
            sb.AppendLine($"BŁĄD: {error}");
            return sb.ToString().TrimEnd();
        }

        if (result.NewEvidence.Count > 0)
        {
            sb.AppendLine("FAKTY (cytuj identyfikatorami):");

            foreach (var e in result.NewEvidence)
                sb.AppendLine(e.ToLine());
        }

        if (result.Hints.Count > 0)
        {
            sb.AppendLine("PODPOWIEDZI (decyzja należy do Ciebie):");

            foreach (var hint in result.Hints)
                sb.AppendLine($"- {hint}");
        }

        return sb.ToString().TrimEnd();
    }

    public string FormatAssessment(AssessmentResult result)
    {
        var c = result.Case;
        var sb = new StringBuilder($"<ocena_sprawy id=\"{c.Id}\">\n");

        if (contextBuilder.IsTestData)
            sb.AppendLine($"{ContextBuilder.TestDataMarker} Dane z symulowanej bazy – fikcyjne firmy.");

        sb.AppendLine($"Firma: {c.CompanyName ?? "nieustalona"}, NIP {c.Nip.ToDisplayString()}, poziom: {InvestigationService.Describe(c.Level)}");

        if (result.Report is null)
        {
            sb.AppendLine("NIE MOŻNA JESZCZE WYDAĆ WERDYKTU. Brakuje obowiązkowych kroków:");

            foreach (var missing in result.MissingMandatory)
                sb.AppendLine($"- {missing}");

            sb.AppendLine("Wykonaj je i wywołaj ocen_ryzyko ponownie.");
            return sb.Append("</ocena_sprawy>").ToString();
        }

        var report = result.Report;

        if (!report.CompanyFound)
        {
            sb.AppendLine("WYNIK: brak danych do oceny – nie znaleziono podmiotu albo Biała lista nie odpowiedziała. Nie podawaj żadnych informacji o tej firmie.");
        }
        else
        {
            sb.AppendLine($"WERDYKT (wyliczony regułami programu – nie zmieniaj go): ryzyko {report.Verdict!.Value.ToPolishVerdict()}");

            if (report.IsIncomplete)
                sb.AppendLine("UWAGA: część źródeł nie odpowiedziała – werdykt opiera się na niepełnych danych (patrz NIE SPRAWDZONO).");
        }

        sb.AppendLine("CO SPRAWDZONO:");

        foreach (var check in report.Checks)
            sb.AppendLine($"- [{ContextBuilder.Label(check.Outcome)}] {check.Source}, {check.CheckedOn:yyyy-MM-dd}: {check.Summary}");

        if (result.FindingEvidence.Count == 0)
        {
            sb.AppendLine("USTALENIA: brak – żadna reguła nie wykazała ryzyka.");
        }
        else
        {
            sb.AppendLine("USTALENIA (od najważniejszego):");

            for (var i = 0; i < report.Findings.Count; i++)
            {
                var finding = report.Findings[i];
                sb.AppendLine(result.FindingEvidence[i].ToLine());

                var laws = knowledge.ForFinding(finding.Code);

                if (laws.Count > 0)
                    sb.AppendLine($"  Podstawa prawna: {string.Join("; ", laws.Select(l => $"[P:{l.Id}] {l.Citation}"))}");
            }
        }

        if (result.OptionalGaps.Count > 0)
        {
            sb.AppendLine("LUKI (nieobowiązkowe – zdecyduj, czy warto je sprawdzić, albo wymień je w raporcie):");

            foreach (var gap in result.OptionalGaps)
                sb.AppendLine($"- {gap}");
        }

        sb.AppendLine("FAKTY W TECZCE:");

        foreach (var e in c.Evidence.Where(e => !e.Statement.StartsWith("USTALENIE", StringComparison.Ordinal)))
            sb.AppendLine(e.ToLine());

        sb.AppendLine($"Wykorzystane zapytania: {c.ToolCalls}/{investigation.Limits.MaxToolCalls}.");
        return sb.Append("</ocena_sprawy>").ToString();
    }

    public static DueDiligenceLevel ParseLevel(string? level) => (level ?? "").Trim().ToLowerInvariant() switch
    {
        "szybki" or "szybka" or "quick" => DueDiligenceLevel.Quick,
        "wzmozony" or "wzmożony" or "wzmozona" or "wzmożona" or "enhanced" => DueDiligenceLevel.Enhanced,
        _ => DueDiligenceLevel.Standard
    };

    private static string Opt(string label, object? value) => value is null or "" ? "" : $", {label}: {value}";
}
