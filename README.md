# DuDi - asystent AI do weryfikacji kontrahentów

**Autorzy:**
- Barbara Gawlik
- Jakub Gronkiewicz
- Aleksandra Dmitruk

**Grupa:** 1

# O projekcie
Projekt obejmuje stworzenie agenta AI, który automatycznie przeprowadza wstępną weryfikację kontrahentów: po wpisaniu NIP-u zbiera dane z KRS, Białej listy VAT, CRBR i list sankcyjnych UE, a następnie przygotowuje raport ryzyka z uzasadnieniem opartym na przepisach.

Agent samodzielnie dobiera kolejne kroki analizy w zależności od tego, co znajdzie, a użytkownik może dopytać o podstawy oceny i zalecane działania. Rozwiązanie obejmuje polskie podmioty i wyłącznie bezpłatne, publiczne źródła. Raport wspiera decyzję użytkownika, ale jej nie podejmuje, i nie zastępuje oceny zdolności kredytowej, a także profesjonalnych usług wywiadowni gospodarczych.

## Stan projektu

Agent **prowadzi dochodzenie**: ma osobne narzędzie dla każdego rejestru i sam decyduje, co sprawdzić dalej. Fakty zbiera do teczki sprawy, a werdykt liczą reguły w C#. Szczegóły i nowe scenariusze opisuje [documents/vision-rozszerzona.md](documents/vision-rozszerzona.md).

| Element | Co mamy |
|---|---|
| Agent | Microsoft Agent Framework (`ChatClientAgent`), warstwowe prompty, odbiorca: księgowa albo compliance |
| Tool calling | 9 narzędzi dochodzenia (`rozpocznij_sprawe`, `biala_lista`, `krs_odpis`, `crbr_beneficjenci`, `sankcje`, `powiazania_osoby`, `rachunek_sprawdz`, `ocen_ryzyko`, `szukaj_przepisu`); obowiązkowe minimum, budżet, limit powiązań i zgoda użytkownika pilnowane w kodzie |
| Skills | 4 procedury ładowane na żądanie (`src/DuDi.Agent/Skills`) + Skill dla deweloperów (`integrations/skills`) |
| MCP | serwer `rejestry-pl` (`src/DuDi.McpServer`): Tools, Resources (`dudi://sprawy`, `dudi://reguly-ryzyka`, `dudi://przepisy`), Prompts (`raport-kontrahenta`, `sprawdz-fakture`) |
| RAG | baza przepisów (`data/knowledge`), wyszukiwanie BM25 + opcjonalnie embeddingi z Ollamy, cytaty `[P:id]` |
| Multi-agent | Śledczy + Recenzent (zasada czterech oczu) i walidator cytatów `[F#]` w kodzie |
| Dane | prawdziwe rejestry: Biała lista VAT i KRS (HTTP), lista sankcyjna UE (CSV). Symulowana baza do testów i demo powiązań |
| Interfejsy | aplikacja webowa (Blazor), czat w konsoli, serwer MCP |

### Wybór modelu

Domyślnym modelem jest **`DeepSeek-V3.1`** udostępniany przez PCSS (`https://llm.hpc.psnc.pl/v1`, API zgodne z OpenAI). W scenariuszach z [eval/cases.md](eval/cases.md) (T01–T03, P01, P08) odpowiadał zwięźle i poprawną polszczyzną, wywoływał właściwe narzędzie, nie halucynował i trzymał się formatu raportu. Uzasadnienie: [documents/model-selection.md](documents/model-selection.md). Tryb agentowy wymaga wielu wywołań narzędzi w jednej turze – `qwen3:4b` w Ollamie zostaje do trybów `Tools` i `Injected`.

## Jak uruchomić

> Instrukcja krok po kroku z kluczem API, przykładami i rozwiązywaniem problemów: [URUCHOMIENIE.md](URUCHOMIENIE.md).

### Wymagania

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- klucz API do modeli PCSS (`llm.hpc.psnc.pl`) w zmiennej `LLM_API_KEY` – klucz nie trafia do repozytorium
- opcjonalnie [Ollama](https://ollama.com/download) (model lokalny, embeddingi)

```bash
export LLM_API_KEY=<twój klucz>          # bash
$env:LLM_API_KEY = "<twój klucz>"        # PowerShell
```

### Aplikacja webowa (dla użytkowników biznesowych)

```bash
# terminal 1: serwer MCP z narzędziami rejestrów
dotnet run --project src/DuDi.McpServer

# terminal 2: aplikacja webowa – http://localhost:5190
dotnet run --project src/DuDi.Web
```

Aplikacja łączy się z serwerem MCP (`Agent:ToolTransport=Mcp`). Bez serwera pokazuje ostrzeżenie i używa narzędzi w procesie. Panel boczny pokazuje przebieg dochodzenia (każde zapytanie z wynikiem i czasem) oraz teczki spraw z faktami. Przycisk „Pobierz dokumentację weryfikacji” zapisuje raport z datami i źródłami.

### Konsola (dla deweloperów)

```bash
dotnet run --project src/DuDi.Cli
```

Komendy: `/nip <NIP> [rachunek]`, `/firmy` (tylko na symulowanej bazie), `/reset`, `/pomoc`, `/wyjdz`. `Ctrl+C` przerywa bieżącą odpowiedź.

### Symulowana baza (demo powiązań, testy, ewaluacja)

Na prawdziwych danych CRBR i powiązania osobowe są „NIE SPRAWDZONO”: CRBR nie ma publicznego API, a publiczny KRS maskuje nazwiska. Pełne dochodzenie z powiązaniami pokazuje symulowana baza (8 fikcyjnych firm, `data/README.md`):

```bash
dotnet run --project src/DuDi.McpServer -- --Data:Source=Mock
dotnet run --project src/DuDi.Web -- --Data:Source=Mock
dotnet run --project src/DuDi.Cli -- --Data:Source=Mock
```

Przykład: „Nowy dostawca, kontrakt roczny: 540-915-36-39”. Agent sam znajduje prezesa w zarządzie spółki w upadłości, bada ją w osobnej sprawie i podnosi ocenę do ŚREDNIEGO ryzyka.

### Serwer MCP dla innych klientów

- **MCP Inspector:** `npx @modelcontextprotocol/inspector`, transport Streamable HTTP, adres `http://localhost:5180/mcp`. Narzędzia działają bez modelu.
- **Claude Code / Claude Desktop / VS Code:** konfiguracja w [integrations/mcp.json](integrations/mcp.json), Skill w [integrations/skills/dudi-weryfikacja](integrations/skills/dudi-weryfikacja/SKILL.md).

### Testy

```bash
dotnet test
```

Testy nie wymagają modelu. Sprawdzają walidację NIP i rachunków, reguły ryzyka, scenariusze z symulowanej bazy, dochodzenie agentowe (minimum, budżet, zgoda, powiązania), walidator cytatów, wyszukiwanie przepisów i parsowanie prawdziwych odpowiedzi API.

Dwa testy integracyjne uruchamia się jawnie:

```bash
DUDI_LIVE_TESTS=1 dotnet test --filter LiveSources                 # prawdziwe rejestry (zużywa limity MF)
DUDI_MCP_URL=http://localhost:5180/mcp dotnet test --filter McpServer   # serwer MCP na --Data:Source=Mock
```

### Konfiguracja

Ustawienia są w `appsettings.json` (`src/DuDi.Cli`, `src/DuDi.Web`, `src/DuDi.McpServer`). Każde można nadpisać argumentem po `--` albo zmienną środowiskową (`Agent__Model=...`).

| Ustawienie | Domyślnie | Opis |
|---|---|---|
| `Agent:ContextMode` | `Agentic` | `Agentic`: dochodzenie agentowe. `Tools`: v1, jedno narzędzie `sprawdz_kontrahenta`. `Injected`: aplikacja dokleja dane. Dwa ostatnie to punkt odniesienia w ewaluacji. |
| `Agent:Audience` | `Ksiegowa` | `Ksiegowa` (prosty język) albo `Compliance` (terminologia, pełne podstawy prawne). |
| `Agent:Review` | `OnIssues` | Recenzent: `Off`, `OnIssues` (gdy walidator wykryje problem), `Always`. |
| `Agent:ToolTransport` | `InProcess` (konsola), `Mcp` (web) | Skąd agent bierze narzędzia. |
| `Agent:McpEndpoint` | `http://localhost:5180/mcp` | Adres serwera `rejestry-pl`. |
| `Agent:Provider` / `Endpoint` / `Model` | `OpenAICompatible` / PCSS / `DeepSeek-V3.1` | Dostawca i model. Ollama: `--Agent:Provider=Ollama --Agent:Endpoint=http://localhost:11434 --Agent:Model=qwen3:4b`. |
| `Data:Source` | `Live` | `Live`: prawdziwe rejestry. `Mock`: symulowana baza. |
| `Data:Mock:UnavailableSources` | `[]` | Symulowana awaria rejestru (`WhiteList`, `Krs`, `Crbr`, `Sanctions`, `Relations`). |
| `Investigation:MaxToolCalls` | `15` | Budżet zapytań na sprawę. |
| `Investigation:MaxRelationDepth` | `2` | Ile poziomów powiązań w głąb. |
| `Investigation:RelatedCompaniesWithoutConsent` | `3` | Ile firm powiązanych bez pytania użytkownika. |
| `Investigation:PaymentThreshold` | `15000` | Próg kwoty, od którego szybka kontrola staje się standardową. |
| `Knowledge:UseEmbeddings` | `false` | Wyszukiwanie semantyczne przez Ollamę (`embeddinggemma`). Bez tego działa BM25. |

## Struktura

```text
ai-credibility-scorer/
├── DuDi.slnx
├── src/
│   ├── DuDi.Core/          domena: NIP/NRB, porty rejestrów, reguły ryzyka, Investigation/ (teczka sprawy, minimum, budżet)
│   ├── DuDi.Sources/       źródła: Live/ (HTTP: Biała lista, KRS; CSV sankcji UE), Mock/ (symulowana baza), mappery API
│   ├── DuDi.Knowledge/     RAG: baza przepisów, BM25 + opcjonalnie embeddingi
│   ├── DuDi.Agent/         agent MAF, prompty warstwowe (Prompts/), Skills/, narzędzia, walidator cytatów, Recenzent
│   ├── DuDi.Composition/   wspólna rejestracja zależności i fabryka agenta (narzędzia w procesie albo z MCP)
│   ├── DuDi.McpServer/     serwer MCP rejestry-pl (Streamable HTTP)
│   ├── DuDi.Web/           aplikacja webowa (Blazor Server)
│   └── DuDi.Cli/           czat w konsoli
├── tests/DuDi.Tests/       testy xUnit
├── data/
│   ├── fixtures/           symulowana baza (fikcyjne firmy) – opis w data/README.md
│   ├── samples/            prawdziwe odpowiedzi API do testów parsowania
│   └── knowledge/          baza przepisów dla RAG
├── integrations/           konfiguracja MCP i Skill dla agentów deweloperskich
├── eval/                   scenariusze ewaluacji (także trajektorie trybu agentowego) i iteracje promptu
└── documents/
    ├── vision.md, vision-rozszerzona.md
    ├── plan-checkpoint-2.md
    ├── architecture.md     architektura, decyzje, wyniki rozpoznania API
    └── model-selection.md
```
