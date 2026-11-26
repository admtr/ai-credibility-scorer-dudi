using DuDi.Sources.Live;
using DuDi.Sources.Mock;

namespace DuDi.Composition;

public enum DataSourceKind
{
    /// <summary>Symulowana baza z plików (data/fixtures) – do testów, ewaluacji i demo powiązań osobowych.</summary>
    Mock,

    /// <summary>Prawdziwe rejestry: Biała lista VAT i KRS przez HTTP, lista sankcyjna UE z pliku CSV. CRBR i powiązania: brak publicznego API.</summary>
    Live
}

/// <summary>Sekcja <c>Data</c> w appsettings.json.</summary>
public sealed class DataOptions
{
    public const string SectionName = "Data";

    public DataSourceKind Source { get; set; } = DataSourceKind.Live;

    public MockDataOptions Mock { get; set; } = new();

    public LiveDataOptions Live { get; set; } = new();
}
