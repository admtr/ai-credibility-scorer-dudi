using System.Net;
using System.Text.RegularExpressions;
using DuDi.Knowledge;
using Microsoft.AspNetCore.Components;

namespace DuDi.Web;

/// <summary>Lekki renderer odpowiedzi agenta: pogrubienia, listy, cytaty faktów [F#] jako znaczniki, przepisy [P:id] jako linki.</summary>
public static partial class MarkdownLite
{
    public static MarkupString Render(string text, KnowledgeBase knowledge)
    {
        var html = WebUtility.HtmlEncode(text);
        html = BoldRegex().Replace(html, "<strong>$1</strong>");
        html = FactRegex().Replace(html, "<span class=\"cite\" title=\"Fakt z teczki sprawy\">$1</span>");
        html = LawRegex().Replace(html, m =>
        {
            var chunk = knowledge.Get(m.Groups[1].Value);
            return chunk?.Url is { Length: > 0 } url
                ? $"<a class=\"law\" href=\"{url}\" target=\"_blank\" rel=\"noopener\" title=\"{WebUtility.HtmlEncode(chunk.Citation)}\">§ {WebUtility.HtmlEncode(chunk.Citation)}</a>"
                : $"<span class=\"law\">{m.Value}</span>";
        });
        html = BulletRegex().Replace(html, "<span class=\"bullet\">•</span> ");
        return new MarkupString(html.Replace("\n", "<br/>"));
    }

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"\[(F\d+)\]")]
    private static partial Regex FactRegex();

    [GeneratedRegex(@"\[P:([A-Za-z0-9\-]+)\]")]
    private static partial Regex LawRegex();

    [GeneratedRegex(@"(?m)^\s*[-*]\s")]
    private static partial Regex BulletRegex();
}
