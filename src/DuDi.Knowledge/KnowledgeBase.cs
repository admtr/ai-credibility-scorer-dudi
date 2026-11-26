using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DuDi.Knowledge;

/// <summary>Fragment bazy wiedzy (zwykle jeden artykuł przepisu albo jedna zasada procedury).</summary>
public sealed record KnowledgeChunk(
    string Id,
    string Title,
    string Act,
    string? Article,
    string Text,
    string? Url,
    IReadOnlyList<string> FindingCodes)
{
    public string Citation => Article is null ? Act : $"{Act}, {Article}";
}

public sealed record KnowledgeHit(KnowledgeChunk Chunk, double Score);

public sealed class KnowledgeOptions
{
    public const string SectionName = "Knowledge";

    /// <summary>Katalog z plikami Markdown bazy wiedzy (ścieżka względna liczona od katalogu aplikacji).</summary>
    public string Path { get; set; } = "data/knowledge";

    /// <summary>Wyszukiwanie semantyczne (embeddingi). Wyłączone domyślnie – działa wtedy samo wyszukiwanie leksykalne BM25.</summary>
    public bool UseEmbeddings { get; set; }

    /// <summary>Adres Ollamy z modelem embeddingów.</summary>
    public string EmbeddingEndpoint { get; set; } = "http://localhost:11434";

    public string EmbeddingModel { get; set; } = "embeddinggemma";

    /// <summary>Plik z zapisanymi wektorami fragmentów – żeby nie liczyć ich przy każdym starcie.</summary>
    public string EmbeddingCacheFile { get; set; } = "knowledge-embeddings.json";
}

/// <summary>
/// Baza wiedzy RAG: przepisy i procedury podzielone na fragmenty z metadanymi (akt, artykuł, kody ustaleń).
/// Wyszukiwanie hybrydowe: BM25 (zawsze) + podobieństwo cosinusowe embeddingów (gdy włączone).
/// Dwa tryby użycia: deterministyczny (<see cref="ForFinding"/> – przepis przypisany do kodu ustalenia)
/// i semantyczny (<see cref="SearchAsync"/> – pytania otwarte użytkownika).
/// </summary>
public sealed class KnowledgeBase
{
    private const double K1 = 1.5;
    private const double B = 0.75;

    private readonly IReadOnlyList<KnowledgeChunk> chunks;
    private readonly List<string[]> tokens;
    private readonly Dictionary<string, int> documentFrequency = new(StringComparer.Ordinal);
    private readonly double averageLength;
    private readonly IEmbeddingGenerator<string, Embedding<float>>? embeddings;
    private readonly KnowledgeOptions options;
    private float[][]? vectors;

    public KnowledgeBase(IReadOnlyList<KnowledgeChunk> chunks, KnowledgeOptions? options = null,
        IEmbeddingGenerator<string, Embedding<float>>? embeddings = null)
    {
        this.chunks = chunks;
        this.options = options ?? new KnowledgeOptions();
        this.embeddings = embeddings;
        tokens = chunks.Select(c => Tokenize($"{c.Title} {c.Act} {c.Article} {c.Text}").ToArray()).ToList();

        foreach (var term in tokens.SelectMany(t => t.Distinct()))
            documentFrequency[term] = documentFrequency.GetValueOrDefault(term) + 1;

        averageLength = tokens.Count == 0 ? 1 : tokens.Average(t => t.Length);
    }

    public IReadOnlyList<KnowledgeChunk> Chunks => chunks;

    public bool UsesEmbeddings => embeddings is not null;

    public static KnowledgeBase Load(KnowledgeOptions options, IEmbeddingGenerator<string, Embedding<float>>? embeddings = null)
    {
        var root = System.IO.Path.IsPathRooted(options.Path) ? options.Path : System.IO.Path.Combine(AppContext.BaseDirectory, options.Path);
        var chunks = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.md").Order(StringComparer.Ordinal).SelectMany(f => KnowledgeMarkdown.Parse(File.ReadAllText(f))).ToList()
            : [];

        return new KnowledgeBase(chunks, options, options.UseEmbeddings ? embeddings : null);
    }

    /// <summary>Przepisy przypisane do kodu ustalenia reguły (np. ACCOUNT_NOT_ON_WHITELIST).</summary>
    public IReadOnlyList<KnowledgeChunk> ForFinding(string findingCode) =>
        chunks.Where(c => c.FindingCodes.Contains(findingCode, StringComparer.OrdinalIgnoreCase)).ToList();

    public KnowledgeChunk? Get(string id) => chunks.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string query, int top = 4, CancellationToken ct = default)
    {
        if (chunks.Count == 0 || string.IsNullOrWhiteSpace(query))
            return [];

        var lexical = Bm25(query);
        var max = lexical.Max();
        var scores = lexical.Select(s => max > 0 ? s / max : 0).ToArray();

        if (embeddings is not null)
        {
            try
            {
                var semantic = await CosineAsync(query, ct);

                for (var i = 0; i < scores.Length; i++)
                    scores[i] = 0.5 * scores[i] + 0.5 * Math.Max(0, semantic[i]);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Brak modelu embeddingów nie może zepsuć odpowiedzi – zostaje wyszukiwanie leksykalne.
            }
        }

        return scores
            .Select((score, i) => new KnowledgeHit(chunks[i], score))
            .Where(h => h.Score > 0.05)
            .OrderByDescending(h => h.Score)
            .Take(top)
            .ToList();
    }

    private double[] Bm25(string query)
    {
        var terms = Tokenize(query).Distinct().ToList();
        var result = new double[chunks.Count];

        for (var i = 0; i < chunks.Count; i++)
        {
            var doc = tokens[i];

            foreach (var term in terms)
            {
                var tf = doc.Count(t => t == term);

                if (tf == 0)
                    continue;

                var df = documentFrequency.GetValueOrDefault(term);
                var idf = Math.Log(1 + (chunks.Count - df + 0.5) / (df + 0.5));
                result[i] += idf * tf * (K1 + 1) / (tf + K1 * (1 - B + B * doc.Length / averageLength));
            }
        }

        return result;
    }

    private async Task<double[]> CosineAsync(string query, CancellationToken ct)
    {
        vectors ??= await LoadOrComputeVectorsAsync(ct);
        var q = (await embeddings!.GenerateAsync([query], cancellationToken: ct))[0].Vector.ToArray();
        return vectors.Select(v => Cosine(q, v)).ToArray();
    }

    private async Task<float[][]> LoadOrComputeVectorsAsync(CancellationToken ct)
    {
        var cacheFile = System.IO.Path.Combine(AppContext.BaseDirectory, options.EmbeddingCacheFile);
        var fingerprint = $"{options.EmbeddingModel}:{string.Join('|', chunks.Select(c => c.Id + c.Text.Length))}";

        if (File.Exists(cacheFile))
        {
            var cached = JsonSerializer.Deserialize<EmbeddingCache>(await File.ReadAllTextAsync(cacheFile, ct));

            if (cached?.Fingerprint == fingerprint)
                return cached.Vectors;
        }

        var generated = await embeddings!.GenerateAsync(chunks.Select(c => $"{c.Title}\n{c.Text}"), cancellationToken: ct);
        var result = generated.Select(e => e.Vector.ToArray()).ToArray();
        await File.WriteAllTextAsync(cacheFile, JsonSerializer.Serialize(new EmbeddingCache(fingerprint, result)), ct);
        return result;
    }

    private static double Cosine(float[] a, float[] b)
    {
        double dot = 0, na = 0, nb = 0;

        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            dot += a[i] * b[i];
            na += a[i] * a[i];
            nb += b[i] * b[i];
        }

        return na == 0 || nb == 0 ? 0 : dot / Math.Sqrt(na * nb);
    }

    /// <summary>
    /// Tokenizacja dla polskiego bez słownika: małe litery, bez diakrytyków, rdzeń = pierwsze 6 znaków
    /// (prosty sposób na odmianę: „rachunku”, „rachunek”, „rachunkiem” → „rachun”).
    /// </summary>
    public static IEnumerable<string> Tokenize(string text)
    {
        var normalized = RemoveDiacritics(text.ToLowerInvariant());
        var word = new StringBuilder();

        foreach (var ch in normalized.Append(' '))
        {
            if (char.IsLetterOrDigit(ch))
            {
                word.Append(ch);
                continue;
            }

            if (word.Length >= 3 && !StopWords.Contains(word.ToString()))
                yield return word.Length > 6 ? word.ToString(0, 6) : word.ToString();

            word.Clear();
        }
    }

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "jest", "nie", "lub", "oraz", "albo", "jak", "czy", "ten", "tej", "tego", "ktory", "ktora", "ktore", "dla", "przez",
        "jesli", "gdy", "sie", "mam", "moge", "jaki", "jakie", "jaka", "co", "the", "and", "pod", "nad", "przy", "tak", "jego"
    };

    private static string RemoveDiacritics(string text)
    {
        var sb = new StringBuilder(text.Length);

        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch == 'ł' ? 'l' : ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private sealed record EmbeddingCache(string Fingerprint, float[][] Vectors);
}

/// <summary>
/// Format pliku bazy wiedzy: sekcja <c>## id | Tytuł</c>, potem linie metadanych
/// (<c>Akt:</c>, <c>Artykuł:</c>, <c>Źródło:</c>, <c>Kody:</c>) i treść do następnej sekcji.
/// </summary>
public static class KnowledgeMarkdown
{
    public static IReadOnlyList<KnowledgeChunk> Parse(string markdown)
    {
        var result = new List<KnowledgeChunk>();
        string? id = null, title = null, act = null, article = null, url = null;
        var codes = new List<string>();
        var text = new StringBuilder();

        void Flush()
        {
            if (id is not null)
                result.Add(new KnowledgeChunk(id, title ?? id, act ?? "", article, text.ToString().Trim(), url, codes.ToList()));

            id = title = act = article = url = null;
            codes.Clear();
            text.Clear();
        }

        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.TrimEnd('\r');

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                var header = line[3..].Split('|', 2, StringSplitOptions.TrimEntries);
                id = header[0];
                title = header.Length > 1 ? header[1] : header[0];
                continue;
            }

            if (id is null)
                continue;

            if (TryMeta(line, "Akt:", out var value)) act = value;
            else if (TryMeta(line, "Artykuł:", out value)) article = value;
            else if (TryMeta(line, "Źródło:", out value)) url = value;
            else if (TryMeta(line, "Kody:", out value)) codes.AddRange(value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            else text.AppendLine(line);
        }

        Flush();
        return result;
    }

    private static bool TryMeta(string line, string prefix, out string value)
    {
        if (line.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = line[prefix.Length..].Trim();
            return true;
        }

        value = "";
        return false;
    }
}
