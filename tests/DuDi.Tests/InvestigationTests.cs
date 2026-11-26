using DuDi.Agent;
using DuDi.Core;
using DuDi.Agent.Tools;
using DuDi.Core.Investigation;
using DuDi.Core.Risk;
using DuDi.Knowledge;

namespace DuDi.Tests;

/// <summary>Tryb agentowy: teczka sprawy, obowiązkowe minimum, budżet, zgoda użytkownika, powiązania i weryfikacja cytatów.</summary>
public class InvestigationTests
{
    private static InvestigationService CreateService(InvestigationLimits? limits = null, params string[] unavailable)
    {
        var source = TestEnvironment.CreateMockSource(unavailable);
        return new InvestigationService(new CaseStore(), source, source, source, source, source,
            RiskScorer.Default, limits ?? new InvestigationLimits(), FixedTimeProvider.Checkpoint);
    }

    private static string Open(InvestigationService s, Nip nip, DueDiligenceLevel level = DueDiligenceLevel.Standard,
        string? account = null, decimal? amount = null, string? parent = null, bool consent = false) =>
        s.StartCase(nip.Value, account, amount, level, parent, consent).Case!.Id;

    private static async Task<AssessmentResult> RunStandardAsync(InvestigationService s, string id)
    {
        await s.CheckWhiteListAsync(id);
        var c = s.Store.Get(id)!;

        if (c.Vat?.Value?.KrsNumber is not null)
        {
            await s.CheckKrsAsync(id);
            await s.CheckBeneficialOwnersAsync(id);
        }

        await s.CheckSanctionsAsync(id, null);
        return await s.AssessAsync(id);
    }

    [Fact]
    public async Task Verdict_IsRefused_UntilMandatoryChecksAreDone()
    {
        var s = CreateService();
        var id = Open(s, MockNips.Gamma);

        var early = await s.AssessAsync(id);
        Assert.Null(early.Report);
        Assert.Contains(early.MissingMandatory, m => m.Contains("biala_lista"));

        await s.CheckWhiteListAsync(id);
        var partial = await s.AssessAsync(id);
        Assert.Null(partial.Report);
        Assert.Contains(partial.MissingMandatory, m => m.Contains("krs_odpis"));
    }

    [Theory]
    [InlineData("9488127353", RiskLevel.Low)]
    [InlineData("9101438731", RiskLevel.Medium)]
    [InlineData("2650172391", RiskLevel.High)]
    [InlineData("8097202819", RiskLevel.Critical)]
    [InlineData("4597795631", RiskLevel.High)]
    public async Task StandardInvestigation_GivesSameVerdictAsFixedChain(string nip, RiskLevel expected)
    {
        var s = CreateService();
        var result = await RunStandardAsync(s, Open(s, Nip.Parse(nip)));

        Assert.Equal(expected, result.Report!.Verdict);
    }

    [Fact]
    public async Task QuickPaymentCheck_WithAccountNotOnList_IsHighRisk()
    {
        var s = CreateService();
        var id = Open(s, MockNips.Beta, DueDiligenceLevel.Quick, MockNips.BetaInvoiceAccountNotOnList.Value, 8_000m);

        await s.CheckWhiteListAsync(id);
        var result = await s.AssessAsync(id);

        Assert.Equal(DueDiligenceLevel.Quick, result.Case.Level);
        Assert.Equal(RiskLevel.High, result.Report!.Verdict);
        Assert.Contains(result.Report.Findings, f => f.Code == FindingCodes.AccountNotOnWhiteList);
    }

    [Fact]
    public void QuickLevel_IsRaisedToStandard_AbovePaymentThreshold()
    {
        var s = CreateService();
        var result = s.StartCase(MockNips.Beta.Value, null, 40_000m, DueDiligenceLevel.Quick, null, false);

        Assert.Equal(DueDiligenceLevel.Standard, result.Case!.Level);
    }

    [Fact]
    public async Task Relations_InvestigatedByAgent_RaiseVerdictOfParentCase()
    {
        var s = CreateService();
        var epsilon = Open(s, MockNips.Epsilon);
        var before = await RunStandardAsync(s, epsilon);
        Assert.Equal(RiskLevel.Low, before.Report!.Verdict);

        var links = await s.FindPersonLinksAsync(epsilon, "Tomasz Wójcik");
        Assert.Contains(links.NewEvidence, e => e.Statement.Contains("DELTA"));

        var gaps = await s.AssessAsync(epsilon);
        Assert.Contains(gaps.OptionalGaps, g => g.Contains("niezbadana firma powiązana"));

        var delta = Open(s, MockNips.Delta, parent: epsilon);
        Assert.Equal(RiskLevel.High, (await RunStandardAsync(s, delta)).Report!.Verdict);

        var after = await s.AssessAsync(epsilon);
        Assert.Equal(RiskLevel.Medium, after.Report!.Verdict);
        Assert.Contains(after.Report.Findings, f => f.Code == FindingCodes.LinkedHighRisk);
    }

    [Fact]
    public async Task Budget_StopsFurtherRegistryCalls()
    {
        var s = CreateService(new InvestigationLimits { MaxToolCalls = 2 });
        var id = Open(s, MockNips.Alfa);

        await s.CheckWhiteListAsync(id);
        await s.CheckKrsAsync(id);
        var third = await s.CheckBeneficialOwnersAsync(id);

        Assert.StartsWith("BUDŻET WYCZERPANY", third.Error);
    }

    [Fact]
    public void RelatedCompanies_AboveLimit_RequireUserConsent_AndDepthIsLimited()
    {
        var s = CreateService(new InvestigationLimits { RelatedCompaniesWithoutConsent = 1, MaxRelationDepth = 1 });
        var root = Open(s, MockNips.Epsilon);
        var first = Open(s, MockNips.Delta, parent: root);

        var refused = s.StartCase(MockNips.Alfa.Value, null, null, DueDiligenceLevel.Standard, root, false);
        Assert.StartsWith("WYMAGANA ZGODA", refused.Error);
        Assert.NotNull(s.StartCase(MockNips.Alfa.Value, null, null, DueDiligenceLevel.Standard, root, true).Case);

        var tooDeep = s.StartCase(MockNips.Gamma.Value, null, null, DueDiligenceLevel.Standard, first, true);
        Assert.StartsWith("LIMIT GŁĘBOKOŚCI", tooDeep.Error);
    }

    [Fact]
    public async Task UnavailableSource_IsAttempted_AndReportedAsNotChecked()
    {
        var s = CreateService(null, "Crbr");
        var result = await RunStandardAsync(s, Open(s, MockNips.Alfa));

        Assert.NotNull(result.Report);
        Assert.True(result.Report!.IsIncomplete);
    }

    [Fact]
    public async Task GroundingValidator_DetectsUnknownCitationsAndWrongVerdict()
    {
        var s = CreateService();
        await RunStandardAsync(s, Open(s, MockNips.Gamma));
        var snapshot = EvidenceSnapshot.From(s.Store);
        var knowledge = KnowledgeBase.Load(new KnowledgeOptions { Path = TestEnvironment.DataPath("knowledge") });

        var good = GroundingValidator.Validate("**Werdykt:** ŚREDNIE – brak sprawozdań [F2]. Podstawa: [P:uor-69].", snapshot, knowledge);
        Assert.Empty(good);

        var bad = GroundingValidator.Validate("**Werdykt:** NISKIE – wszystko dobrze [F99], zob. [P:zmyslony].", snapshot, knowledge);
        Assert.Equal(3, bad.Count);
    }

    [Fact]
    public async Task Knowledge_FindsLegalBasis_ForPaymentQuestion()
    {
        var knowledge = KnowledgeBase.Load(new KnowledgeOptions { Path = TestEnvironment.DataPath("knowledge") });

        var hits = await knowledge.SearchAsync("co grozi za zapłatę na rachunek spoza białej listy");

        Assert.Contains(hits.Take(3), h => h.Chunk.Id is "op-117ba" or "cit-15d" or "zaw-nr");
        Assert.NotEmpty(knowledge.ForFinding(FindingCodes.SanctionsHit));
    }

    [Fact]
    public async Task Tools_ReturnCitableFacts_AndAssessmentWithLegalBasis()
    {
        var s = CreateService();
        var knowledge = KnowledgeBase.Load(new KnowledgeOptions { Path = TestEnvironment.DataPath("knowledge") });
        var tools = new InvestigationTools(s, knowledge, new ContextBuilder(isTestData: true));

        var opened = await tools.StartCaseAsync(MockNips.Beta.Value, "szybki", MockNips.BetaInvoiceAccountNotOnList.Value);
        Assert.Contains("SPRAWA S1", opened);

        var wl = await tools.WhiteListAsync("S1");
        Assert.Contains("[F2] Rachunek", wl);

        var assessment = await tools.AssessAsync("S1");
        Assert.Contains("ryzyko WYSOKIE", assessment);
        Assert.Contains("[P:op-117ba]", assessment);
    }
}
