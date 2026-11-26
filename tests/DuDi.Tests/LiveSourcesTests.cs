using DuDi.Composition;
using DuDi.Core;
using DuDi.Core.Investigation;
using DuDi.Core.Risk;
using DuDi.Knowledge;
using Microsoft.Extensions.DependencyInjection;

namespace DuDi.Tests;

/// <summary>
/// Test na prawdziwych rejestrach (Biała lista VAT, KRS, lista sankcyjna UE). Domyślnie pomijany – zużywa limity zapytań MF
/// i pobiera ok. 5 MB listy sankcyjnej. Uruchomienie: DUDI_LIVE_TESTS=1 dotnet test --filter Live
/// </summary>
public class LiveSourcesTests
{
    private static bool Enabled => Environment.GetEnvironmentVariable("DUDI_LIVE_TESTS") == "1";

    [Fact]
    public async Task LiveInvestigation_OfLargePublicCompany_UsesRealRegisters()
    {
        if (!Enabled)
            return;

        var services = new ServiceCollection()
            .AddDuDiCore()
            .AddDuDiSources(new DataOptions { Source = DataSourceKind.Live })
            .AddDuDiKnowledge(new KnowledgeOptions())
            .BuildServiceProvider();

        using var scope = services.CreateScope();
        var investigation = scope.ServiceProvider.GetRequiredService<InvestigationService>();

        // Orlen S.A. – duża spółka publiczna (te same dane co w data/samples).
        var id = investigation.StartCase("7740001454", null, null, DueDiligenceLevel.Standard, null, false).Case!.Id;
        var wl = await investigation.CheckWhiteListAsync(id);
        Assert.Contains("ORLEN", wl.NewEvidence[0].Statement, StringComparison.OrdinalIgnoreCase);

        var krs = await investigation.CheckKrsAsync(id);
        Assert.Contains("Odpis KRS", krs.NewEvidence[0].Statement);

        await investigation.CheckBeneficialOwnersAsync(id);
        await investigation.CheckSanctionsAsync(id, null);
        var result = await investigation.AssessAsync(id);

        Assert.NotNull(result.Report!.Verdict);
        Assert.True(result.Report.IsIncomplete); // CRBR bez publicznego API = NIE SPRAWDZONO
        Assert.DoesNotContain(result.Report.Findings, f => f.Code == FindingCodes.SanctionsHit);
    }
}
