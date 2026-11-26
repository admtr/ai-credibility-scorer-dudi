using DuDi.Agent;
using DuDi.Composition;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace DuDi.Tests;

/// <summary>
/// Test integracyjny serwera MCP rejestry-pl przez prawdziwego klienta MCP (bez modelu językowego).
/// Wymaga uruchomionego serwera na symulowanej bazie:
///   dotnet run --project src/DuDi.McpServer -- --Data:Source=Mock
///   DUDI_MCP_URL=http://localhost:5180/mcp dotnet test --filter McpServer
/// </summary>
public class McpServerTests
{
    private static string? Url => Environment.GetEnvironmentVariable("DUDI_MCP_URL");

    [Fact]
    public async Task Client_DiscoversTools_RunsInvestigation_AndReadsCaseResource()
    {
        if (Url is null)
            return;

        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(Url) }));

        var tools = await client.ListToolsAsync();
        Assert.Contains(tools, t => t.Name == "rozpocznij_sprawe");
        Assert.Contains(tools, t => t.Name == "ocen_ryzyko");

        var opened = await client.CallToolAsync("rozpocznij_sprawe", new Dictionary<string, object?> { ["nip"] = "8097202819" });
        var caseId = System.Text.RegularExpressions.Regex.Match(Text(opened), @"SPRAWA (S\d+)").Groups[1].Value;

        foreach (var step in new[] { "biala_lista", "krs_odpis", "crbr_beneficjenci", "sankcje" })
            await client.CallToolAsync(step, new Dictionary<string, object?> { ["sprawaId"] = caseId });

        var assessment = Text(await client.CallToolAsync("ocen_ryzyko", new Dictionary<string, object?> { ["sprawaId"] = caseId }));
        Assert.Contains("ryzyko KRYTYCZNE", assessment);

        var resource = await client.ReadResourceAsync(McpUris.Cases);
        var snapshot = EvidenceSnapshot.FromJson(string.Concat(resource.Contents.OfType<TextResourceContents>().Select(c => c.Text)));
        Assert.Contains(snapshot.Cases, c => c.Id == caseId && c.Verdict == "KRYTYCZNE");

        var prompts = await client.ListPromptsAsync();
        Assert.Contains(prompts, p => p.Name == "sprawdz-fakture");
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
}
