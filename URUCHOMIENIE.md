# Uruchomienie DuDi z kluczem API

Instrukcja krok po kroku dla aplikacji webowej, konsoli i serwera MCP. Pełny opis konfiguracji jest w [README.md](README.md).

## 1. Wymagania

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Sprawdzenie: `dotnet --list-sdks`.
  Jeśli SDK jest zainstalowane skryptem w folderze użytkownika (`%USERPROFILE%\.dotnet`), dodaj ten folder do PATH:
  ```powershell
  $env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
  ```
- Klucz API do modeli PCSS (`https://llm.hpc.psnc.pl`). Klucz trzymamy wyłącznie w zmiennej środowiskowej i **nie commitujemy** go do repozytorium.

## 2. Klucz API

```powershell
$env:LLM_API_KEY = "<twój klucz>"        # PowerShell
```

```bash
export LLM_API_KEY=<twój klucz>          # bash
```

Zmienna działa tylko w bieżącym oknie terminala. Każdy terminal, który uruchamia agenta (aplikacja webowa albo konsola), musi ją mieć. Serwer MCP klucza nie potrzebuje, bo nie korzysta z modelu.

## 3. Aplikacja webowa na symulowanej bazie (zalecane demo)

Symulowana baza pokazuje pełne dochodzenie, także z powiązaniami osobowymi. Na prawdziwych danych CRBR i powiązania są zawsze „NIE SPRAWDZONO”.

```powershell
# terminal 1 – serwer MCP z narzędziami rejestrów (http://localhost:5180/mcp)
dotnet run --project src/DuDi.McpServer -- --Data:Source=Mock

# terminal 2 – aplikacja webowa (http://localhost:5190)
$env:LLM_API_KEY = "<twój klucz>"
dotnet run --project src/DuDi.Web -- --Data:Source=Mock
```

Otwórz http://localhost:5190 i wypróbuj:

| Wiadomość | Co powinno się stać |
|---|---|
| `Sprawdź 925-575-73-34, faktura na 18 400 zł, rachunek 20 1240 1037 9198 6621 8187 1482` | werdykt WYSOKIE: rachunku nie ma na Białej liście, podstawa prawna art. 117ba Ordynacji i art. 15d CIT |
| `Nowy dostawca, kontrakt roczny: 540-915-36-39` | agent sam znajduje powiązaną spółkę w upadłości, bada ją i ocenia ryzyko jako ŚREDNIE |
| `Czy mogę współpracować z firmą 809-720-28-19?` | werdykt KRYTYCZNE: beneficjent na liście sankcyjnej |

Obie usługi muszą działać z tym samym `--Data:Source`. W prawym panelu widać przebieg dochodzenia i teczki spraw. Jeśli serwer MCP nie działa, aplikacja pokaże ostrzeżenie i użyje narzędzi w procesie.

## 4. Aplikacja webowa na prawdziwych rejestrach

```powershell
dotnet run --project src/DuDi.McpServer                 # terminal 1
dotnet run --project src/DuDi.Web                       # terminal 2 (z LLM_API_KEY)
```

Biała lista VAT i KRS są odpytywane na żywo. Lista sankcyjna UE (ok. 5 MB) pobiera się przy pierwszym sprawdzeniu do `%LOCALAPPDATA%\DuDi` i jest odświeżana raz na dobę. Biała lista ma dzienne limity zapytań, dlatego nie testujcie na niej w pętli.

## 5. Konsola

```powershell
$env:LLM_API_KEY = "<twój klucz>"
dotnet run --project src/DuDi.Cli -- --Data:Source=Mock
```

Komendy: `/nip <NIP> [rachunek]`, `/firmy`, `/reset`, `/pomoc`, `/wyjdz`. Konsola domyślnie używa narzędzi w procesie. Przez MCP: `--Agent:ToolTransport=Mcp`, przy uruchomionym serwerze.

## 6. Przydatne przełączniki

```powershell
--Agent:Audience=Compliance            # raport z terminologią i pełną podstawą prawną
--Agent:Review=Always                  # Recenzent sprawdza każdą odpowiedź
--Agent:ContextMode=Tools              # wersja v1 (jedno narzędzie) – do porównania w ewaluacji
--Data:Mock:UnavailableSources:0=Krs   # symulowana awaria rejestru
--Investigation:MaxToolCalls=3         # mały budżet zapytań – test warunku zatrzymania
```

## 7. Serwer MCP bez modelu

Narzędzia można wywoływać bez klucza i bez LLM przez MCP Inspector:

```powershell
dotnet run --project src/DuDi.McpServer -- --Data:Source=Mock
npx @modelcontextprotocol/inspector     # transport: Streamable HTTP, URL: http://localhost:5180/mcp
```

## Rozwiązywanie problemów

| Objaw | Przyczyna |
|---|---|
| „Ustaw zmienną środowiskową LLM_API_KEY” | brak klucza w tym terminalu |
| „Serwer MCP … nie odpowiada” | serwer MCP nie działa albo ma inny port. Aplikacja i tak działa na narzędziach w procesie |
| „przekroczono dzienny limit zapytań do Białej listy” | limit MF – przełącz na `--Data:Source=Mock` albo spróbuj następnego dnia |
| `dotnet` nie jest rozpoznawany | brak SDK w PATH (patrz punkt 1) |
