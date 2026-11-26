using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using DuDi.Core;
using DuDi.Core.Registry;
using DuDi.Sources.Krs;
using DuDi.Sources.Sanctions;
using DuDi.Sources.WhiteList;

namespace DuDi.Sources.Live;

/// <summary>Sekcja <c>Data:Live</c> w appsettings.json – adresy prawdziwych rejestrów.</summary>
public sealed class LiveDataOptions
{
    public string WhiteListBaseUrl { get; set; } = "https://wl-api.mf.gov.pl/";

    public string KrsBaseUrl { get; set; } = "https://api-krs.ms.gov.pl/";

    /// <summary>Skonsolidowana lista sankcji finansowych UE (CSV). Token jest publiczny – podany w dokumentacji EU FSF.</summary>
    public string EuSanctionsCsvUrl { get; set; } =
        "https://webgate.ec.europa.eu/fsd/fsf/public/files/csvFullSanctionsList_1_1/content?token=dG9rZW4tMjAxNw";

    /// <summary>Gdzie zapisać pobraną listę sankcyjną (ok. 5 MB), żeby nie pobierać jej przy każdym starcie.</summary>
    public string CacheDirectory { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuDi");

    /// <summary>Jak długo trzymać odpowiedzi rejestrów w pamięci. Biała lista ma dzienne limity zapytań.</summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromHours(12);

    public TimeSpan SanctionsRefresh { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);
}

/// <summary>Prosty cache odpowiedzi w pamięci z czasem życia.</summary>
internal sealed class ResponseCache(TimeSpan duration)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, object? Value)> items = new();

    public async Task<T> GetOrAddAsync<T>(string key, Func<Task<T>> factory)
    {
        if (items.TryGetValue(key, out var hit) && DateTimeOffset.UtcNow - hit.At < duration)
            return (T)hit.Value!;

        var value = await factory();
        items[key] = (DateTimeOffset.UtcNow, value);
        return value;
    }
}

/// <summary>Biała lista VAT – prawdziwe API MF (<c>wl-api.mf.gov.pl</c>), bez klucza, z dziennymi limitami.</summary>
public sealed class WhiteListHttpSource(HttpClient http, LiveDataOptions options) : IVatWhiteListSource
{
    private readonly ResponseCache cache = new(options.CacheDuration);

    public Task<VatSubject?> GetVatSubjectAsync(Nip nip, DateOnly date, CancellationToken cancellationToken = default) =>
        cache.GetOrAddAsync($"search:{nip.Value}:{date}", async () =>
        {
            var json = await GetAsync($"api/search/nip/{nip.Value}?date={Format(date)}", cancellationToken);
            return WhiteListMapper.ToVatSubject(RegistryJson.Deserialize<WhiteListSearchResponse>(json, "odpowiedź Białej listy"));
        });

    public Task<bool> IsAccountAssignedAsync(Nip nip, BankAccountNumber account, DateOnly date, CancellationToken cancellationToken = default) =>
        cache.GetOrAddAsync($"check:{nip.Value}:{account.Value}:{date}", async () =>
        {
            var json = await GetAsync($"api/check/nip/{nip.Value}/bank-account/{account.Value}?date={Format(date)}", cancellationToken);
            return WhiteListMapper.IsAccountAssigned(RegistryJson.Deserialize<WhiteListCheckResponse>(json, "odpowiedź Białej listy"));
        });

    private async Task<string> GetAsync(string path, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(path, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new SourceUnavailableException(SourceNames.WhiteList, "przekroczono dzienny limit zapytań do Białej listy – spróbuj jutro");

            if (!response.IsSuccessStatusCode)
                throw new SourceUnavailableException(SourceNames.WhiteList, $"HTTP {(int)response.StatusCode}: {Trim(body)}");

            return body;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SourceUnavailableException(SourceNames.WhiteList, $"brak połączenia z Białą listą ({ex.Message})", ex);
        }
    }

    private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static string Trim(string text) => text.Length > 200 ? text[..200] + "…" : text;
}

/// <summary>KRS – prawdziwe API Ministerstwa Sprawiedliwości (<c>api-krs.ms.gov.pl</c>), odpis aktualny w JSON.</summary>
public sealed class KrsHttpSource(HttpClient http, LiveDataOptions options) : IKrsSource
{
    private readonly ResponseCache cache = new(options.CacheDuration);

    public Task<KrsEntry?> GetKrsEntryAsync(string krsNumber, CancellationToken cancellationToken = default) =>
        cache.GetOrAddAsync($"krs:{krsNumber}", async () =>
        {
            // Rejestr przedsiębiorców (P), a gdy brak – rejestr stowarzyszeń (S).
            foreach (var register in new[] { "P", "S" })
            {
                try
                {
                    using var response = await http.GetAsync($"api/krs/OdpisAktualny/{krsNumber.Trim()}?rejestr={register}&format=json", cancellationToken);

                    if (response.StatusCode == HttpStatusCode.NotFound)
                        continue;

                    var body = await response.Content.ReadAsStringAsync(cancellationToken);

                    if (!response.IsSuccessStatusCode)
                        throw new SourceUnavailableException(SourceNames.Krs, $"HTTP {(int)response.StatusCode}: {WhiteListHttpSource.Trim(body)}");

                    return KrsMapper.ToKrsEntry(RegistryJson.Deserialize<KrsOdpisResponse>(body, "odpis KRS"));
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    throw new SourceUnavailableException(SourceNames.Krs, $"brak połączenia z API KRS ({ex.Message})", ex);
                }
            }

            return (KrsEntry?)null;
        });
}

/// <summary>
/// Skonsolidowana lista sankcji finansowych UE: plik CSV pobierany okresowo i zapisywany lokalnie, przeszukiwany w pamięci.
/// </summary>
public sealed class EuSanctionsFileSource(HttpClient http, LiveDataOptions options) : ISanctionsSource
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IReadOnlyList<SanctionsListEntry>? entries;

    public async Task<IReadOnlyList<SanctionHit>> CheckSanctionsAsync(string name, CancellationToken cancellationToken = default)
    {
        var list = await LoadAsync(cancellationToken);

        return list
            .Where(e => NameMatcher.Matches(name, e.WholeName))
            .DistinctBy(e => e.LogicalId)
            .Select(e => new SanctionHit(name, e.WholeName, e.Programme, e.ReferenceNumber))
            .ToList();
    }

    private async Task<IReadOnlyList<SanctionsListEntry>> LoadAsync(CancellationToken ct)
    {
        if (entries is not null)
            return entries;

        await gate.WaitAsync(ct);

        try
        {
            if (entries is not null)
                return entries;

            Directory.CreateDirectory(options.CacheDirectory);
            var file = Path.Combine(options.CacheDirectory, "eu-sanctions.csv");
            var fresh = File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < options.SanctionsRefresh;

            if (!fresh)
            {
                try
                {
                    var csv = await http.GetStringAsync(options.EuSanctionsCsvUrl, ct);
                    await File.WriteAllTextAsync(file, csv, ct);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    if (!File.Exists(file))
                        throw new SourceUnavailableException(SourceNames.Sanctions, $"nie udało się pobrać listy sankcyjnej UE ({ex.Message})", ex);

                    // Starsza kopia jest lepsza niż żadna – ale wciąż prawdziwa lista UE.
                }
            }

            entries = EuSanctionsCsv.Parse(await File.ReadAllTextAsync(file, ct));
            return entries;
        }
        finally
        {
            gate.Release();
        }
    }
}

/// <summary>
/// Źródło, dla którego nie ma publicznego API (CRBR – tylko wyszukiwarka WWW; powiązania osobowe – publiczny KRS maskuje nazwiska).
/// Każde zapytanie kończy się „NIE SPRAWDZONO” z linkiem do ręcznej weryfikacji, nigdy cichym „OK”.
/// </summary>
public sealed class NoPublicApiSource : ICrbrSource, IPersonRelationsSource
{
    public Task<BeneficialOwnersInfo?> GetBeneficialOwnersAsync(Nip nip, CancellationToken cancellationToken = default) =>
        throw new SourceUnavailableException(SourceNames.Crbr,
            "CRBR nie udostępnia publicznego API – sprawdź ręcznie w wyszukiwarce https://crbr.podatki.gov.pl");

    public Task<IReadOnlyList<CompanyLink>> FindCompaniesByPersonAsync(string fullName, CancellationToken cancellationToken = default) =>
        throw new SourceUnavailableException(SourceNames.Relations,
            "publiczne API KRS maskuje imiona i nazwiska, więc powiązań osobowych nie da się wyszukać automatycznie – sprawdź ręcznie w wyszukiwarce KRS (https://wyszukiwarka-krs.ms.gov.pl)");
}
