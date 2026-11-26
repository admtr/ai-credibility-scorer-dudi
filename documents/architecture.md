# Architektura DuDi

## Przepływ

```text
 Użytkownik biznesowy           Deweloper / inny agent AI
        │                                │
┌───────▼──────────────┐  ┌──────────────▼──────────────┐
│ DuDi.Web (Blazor)    │  │ Claude Code / VS Code /      │
│ DuDi.Cli (konsola)   │  │ MCP Inspector / ERP          │
└───────┬──────────────┘  └──────────────┬──────────────┘
        │ DuDiAgentFactory                │
┌───────▼──────────────────────────┐      │
│ DuDi.Agent (MAF)                 │      │
│  Śledczy: ChatClientAgent        │      │
│   + prompty warstwowe            │      │
│   + Skills (AgentSkillsProvider) │      │
│  GroundingValidator ([F#],[P:id])│      │
│  Recenzent: ChatClientAgent      │      │
└───────┬───────────────┬──────────┘      │
        │ w procesie    │ klient MCP      │ MCP (Streamable HTTP)
        │               └──────────┐      │
        │                ┌─────────▼──────▼─────────────────────┐
        │                │ DuDi.McpServer „rejestry-pl”          │
        │                │  Tools: narzędzia dochodzenia         │
        │                │  Resources: dudi://sprawy, reguły,    │
        │                │             przepisy                  │
        │                │  Prompts: raport-kontrahenta,         │
        │                │           sprawdz-fakture             │
        │                └─────────┬────────────────────────────┘
┌───────▼──────────────────────────▼───────────────────────────┐
│ InvestigationTools (DuDi.Agent) – te same funkcje w obu trybach │
│ InvestigationService + CaseStore (DuDi.Core.Investigation)      │
│  teczka sprawy, obowiązkowe minimum, budżet, zgoda, powiązania  │
│ RiskScorer + 7 reguł IRiskRule – deterministyczny werdykt        │
│ KnowledgeBase (DuDi.Knowledge) – RAG z przepisów                 │
└───────┬─────────────────────────────────────────────────────────┘
┌───────▼─────────────────────────────────────────────────────────┐
│ DuDi.Sources: Live (Biała lista, KRS przez HTTP; CSV sankcji UE; │
│ CRBR i powiązania = NIE SPRAWDZONO) albo Mock (data/fixtures)    │
└──────────────────────────────────────────────────────────────────┘
```

Przykładowa tura w trybie `Agentic` (symulowana baza, „Nowy dostawca, kontrakt roczny: 540-915-36-39”):

1. Agent wczytuje Skill `weryfikacja-nowego-dostawcy` i wywołuje `rozpocznij_sprawe(nip, poziom=wzmozony)` → sprawa S1 z listą obowiązkowych kroków.
2. `biala_lista(S1)` → fakt [F1] z numerem KRS. Agent decyduje: `krs_odpis(S1)` → [F2], w zarządzie Tomasz Wójcik.
3. `crbr_beneficjenci`, `sankcje` (firma + zarząd + beneficjenci), `powiazania_osoby(S1, Tomasz Wójcik)` → zasiada w zarządzie spółki „w upadłości”.
4. Agent sam otwiera sprawę S2 dla tej spółki (`sprawaNadrzedna=S1`), bada ją i wywołuje `ocen_ryzyko(S2)` → WYSOKIE.
5. `ocen_ryzyko(S1)` → ŚREDNIE (powiązanie z firmą wysokiego ryzyka), z podstawą prawną [P:…] i lukami.
6. Agent pisze raport z cytatami. `GroundingValidator` sprawdza cytaty i werdykt. Przy problemie Recenzent zgłasza uwagi, a Śledczy poprawia odpowiedź.

## Najważniejsze decyzje

| Decyzja | Dlaczego |
|---|---|
| **Agent decyduje, co sprawdzić; kod pilnuje granic** | Kolejność zapytań zależy od faktów, np. powiązana firma w upadłości. Tego nie da się zapisać w stałym łańcuchu, a model robi to dobrze. Bezpieczeństwa i kompletności nie zostawiamy jednak modelowi. `InvestigationPolicy` nie wyda werdyktu bez obowiązkowego minimum, a budżet, limit głębokości i zgoda użytkownika są egzekwowane w narzędziach. To zasada z wykładu: „Skill prowadzi, kod pilnuje reguł”. |
| **Teczka sprawy (working state) z identyfikatorami faktów** | Każdy fakt ma `[F#]`, źródło i datę (provenance). Agent cytuje identyfikatory, a `GroundingValidator` sprawdza je w kodzie razem ze zgodnością werdyktu. Halucynacja staje się mierzalnym błędem. |
| **Werdykt liczą reguły w C# (`IRiskRule`)** | Bez zmian względem v1: powtarzalny i testowalny. `ocen_ryzyko` uruchamia te same reguły na profilu zbudowanym z teczki. |
| **Poziomy kontroli (szybki / standard / wzmożony)** | Podejście oparte na ryzyku z AML. Model dobiera poziom według Skilla, a kod go podnosi, gdy kwota przekracza 15 000 zł. |
| **Microsoft Agent Framework** | Ten sam stos co w przykładach z zajęć. `ChatClientAgent` obsługuje pętlę tool callingu, `AgentSkillsProvider` daje progressive disclosure Skills (`load_skill`, `read_skill_resource`). |
| **Warstwowe prompty** | `core.md` (zasady nie do złamania) + `mode-agentic.md` (jak prowadzić dochodzenie) + `format.md` + `audience-*.md`. Procedury konkretnych zadań są w Skills, nie w system prompcie. Tryby v1 używają zamrożonego promptu `mode-tools.md` jako punktu odniesienia. |
| **Recenzent jako drugi agent** | Kurs: „nowy agent tylko wtedy, gdy wnosi nową rolę”. Recenzent nie ma narzędzi i ocenia raport tylko względem dowodów (zasada czterech oczu z compliance). Domyślnie włącza się, gdy walidator wykryje problem, więc nie podwaja kosztu każdej tury. |
| **MCP: serwer `rejestry-pl`** | Jeden serwer, wielu klientów: aplikacja webowa, konsola, Claude Code/Desktop, Inspector, ERP. Świadomy podział: **Tools** (działania), **Resources** (teczki do weryfikacji cytatów, opis reguł, baza przepisów), **Prompts** (szablony wybierane przez użytkownika). Serwer jest granicą: trzyma cache i limity zapytań do MF, a model nie widzi URL-i. |
| **MCP a tool calling w procesie** | Te same `InvestigationTools` są wystawione na dwa sposoby. W procesie: `AIFunction` przekazane modelowi. Przez MCP: `McpServerTool.Create(AIFunction)` po stronie serwera, a po stronie agenta `ListToolsAsync()`. Różnica: MCP standaryzuje udostępnianie i odkrywanie narzędzi (`tools/list`) między procesami i klientami. O wyborze narzędzia nadal decyduje model przez tool calling. |
| **RAG: BM25 + opcjonalne embeddingi** | Korpus jest mały (ok. 20 fragmentów), a pytania zawierają charakterystyczne słowa („rachunek”, „Biała lista”, „upadłość”). BM25 z prostym rdzeniem dla polskiego działa bez pobierania modelu. Embeddingi (`embeddinggemma`) włącza się konfiguracją. Dwa tryby: deterministyczny (kod ustalenia → przepis) i semantyczny (`szukaj_przepisu`). |
| **Prawdziwe rejestry z jawnymi lukami** | Biała lista VAT i KRS przez HTTP (cache 12 h), lista sankcyjna UE z oficjalnego CSV (odświeżana co 24 h). CRBR i powiązania osobowe nie mają publicznego źródła, więc zawsze dają „NIE SPRAWDZONO” z linkiem do ręcznej weryfikacji, nigdy ciche „OK”. |
| **Obserwowalność** | `ToolActivityFeed` opakowuje każde narzędzie, także z MCP, i rejestruje nazwę, argumenty, wynik i czas. UI pokazuje z tego oś czasu, a ewaluacja trajektorię. |
| **Stan rozmowy jako Scoped** | Teczki, agent i oś czasu żyją w zakresie DI: jeden na sesję konsoli, jeden na kartę przeglądarki w Blazor Server. |

## Rozpoznanie API (spike, 2026-11-03)

| Źródło | Wynik rozpoznania | Wniosek dla etapów 3–4 |
|---|---|---|
| **Biała lista VAT** `wl-api.mf.gov.pl` | Działa bez klucza. `search/nip` zwraca nazwę, status VAT, **numer KRS** i rachunki (dla Orlenu 236 rachunków, wszystkie z poprawną sumą kontrolną). `check/nip/{nip}/bank-account/{nrb}` zwraca `TAK`/`NIE`. Niepoprawny NIP daje HTTP 400 `{"code":"WL-115"}`. Zapytania zbiorcze `search/nips`, `search/bank-accounts` (do 30 pozycji). | Klient HTTP + cache. Według dokumentacji MF obowiązują dzienne limity zapytań (nie testowaliśmy ich), więc tryb Mock zostaje domyślny na demo. |
| **KRS** `api-krs.ms.gov.pl/api/krs/OdpisAktualny/{krs}?rejestr=P&format=json` | Działa bez klucza. Nieistniejący numer daje 404. Dział 3 zawiera wzmianki o sprawozdaniach (`zaOkresOdDo`), dział 6 `postepowanieUpadlosciowe` (sprawdzone na spółce w upadłości). **Imiona, nazwiska i PESEL osób są zamaskowane** (`"F*****"`). | Łańcuch NIP → WL → KRS działa. **Powiązań osobowych i sankcji dla członków zarządu nie da się sprawdzić na publicznym API KRS** – potrzebne inne źródło (np. pełny odpis PDF lub komercyjne API) albo zawężenie funkcji. Struktury sekcji likwidacji jeszcze nie potwierdziliśmy (mapper sprawdza też dopisek „W LIKWIDACJI” w nazwie). |
| **Lista sankcyjna UE** | Pełny plik CSV (ok. 4,7 MB, ok. 16 tys. wierszy) jest dostępny pod publicznym adresem z tokenem z dokumentacji EU FSF. Separator `;`, wiele wierszy na podmiot. | Pobieranie okresowe + lokalny indeks. Parser `EuSanctionsCsv` czyta już prawdziwy format. Do zrobienia: dopasowanie rozmyte (odmiana, transliteracja). |
| **Lista MSWiA** | Strona gov.pl (HTML). | Do rozpoznania format (HTML/PDF). |
| **CRBR** | Wyszukiwarka `crbr.podatki.gov.pl` to aplikacja webowa. Nie znaleźliśmy publicznego API. | Plan B: format własny w mocku, a w raporcie link do ręcznej weryfikacji. |

## Ograniczenia (stan obecny)

- Na prawdziwych danych CRBR i powiązania osobowe są „NIE SPRAWDZONO” (brak publicznego API, maskowanie nazwisk w KRS). Pełne dochodzenie z powiązaniami działa na symulowanej bazie.
- Lista sankcyjna MSWiA, CEIDG i Krajowy Rejestr Zadłużonych – tylko ręcznie (linki w zaleceniach).
- Dopasowanie nazwisk jest dokładne (bez diakrytyków, wielkości liter i kolejności słów), bez transliteracji. Agent może sprawdzić warianty pisowni sam.
- Baza przepisów to streszczenia przygotowane dla agenta, nie teksty urzędowe.
- W trybie MCP teczki są w pamięci serwera i wspólne dla jego klientów (identyfikatory S1, S2, …). Restart serwera je czyści.
- Recenzent poprawia odpowiedź w tej samej sesji, więc w historii zostaje też pierwsza wersja.
- Tryb agentowy nie był jeszcze uruchamiany na żywym modelu w tej wersji. Testy obejmują narzędzia, politykę i walidator bez LLM.
