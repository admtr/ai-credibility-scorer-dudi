using System.Text.Json;
using System.Text.Json.Serialization;
using DuDi.Core.Investigation;
using DuDi.Core.Risk;

namespace DuDi.Agent;

/// <summary>Migawka teczek spraw – do weryfikacji cytatów i dla Recenzenta (w procesie albo z zasobu MCP <c>dudi://sprawy</c>).</summary>
public sealed record CaseSnapshot(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("nip")] string Nip,
    [property: JsonPropertyName("firma")] string? Company,
    [property: JsonPropertyName("glebokosc")] int Depth,
    [property: JsonPropertyName("werdykt")] string? Verdict,
    [property: JsonPropertyName("fakty")] IReadOnlyList<string> Evidence);

public sealed class EvidenceSnapshot(IReadOnlyList<CaseSnapshot> cases)
{
    public IReadOnlyList<CaseSnapshot> Cases => cases;

    public bool HasEvidence(string id) => cases.Any(c => c.Evidence.Any(e => e.StartsWith($"[{id}]", StringComparison.OrdinalIgnoreCase)));

    public bool AnyEvidence => cases.Any(c => c.Evidence.Count > 0);

    /// <summary>Najnowsza oceniona sprawa główna (głębokość 0).</summary>
    public CaseSnapshot? LatestRootAssessed => cases
        .Where(c => c.Depth == 0 && c.Verdict is not null)
        .OrderByDescending(c => int.TryParse(c.Id.AsSpan(1), out var n) ? n : 0)
        .FirstOrDefault();

    public static EvidenceSnapshot From(CaseStore store) => new(store.All.Select(c => new CaseSnapshot(
        c.Id, c.Nip.ToDisplayString(), c.CompanyName, c.Depth,
        c.LastAssessment?.Verdict?.ToPolishVerdict() ?? (c.LastAssessment is not null ? "brak oceny" : null),
        c.Evidence.Select(e => e.ToLine()).ToList())).ToList());

    public string ToJson() => JsonSerializer.Serialize(cases, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public static EvidenceSnapshot FromJson(string json) => new(JsonSerializer.Deserialize<List<CaseSnapshot>>(json) ?? []);
}
