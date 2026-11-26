# DuDi – rozszerzona wizja

> Uzupełnienie [vision.md](vision.md) (wizja zatwierdzona na etapie 1). Ten dokument opisuje, jak rozszerzyliśmy projekt
> po checkpoincie 2: z jednego, stałego sprawdzenia w konsoli do agenta, który prowadzi dochodzenie, i produktu dla dwóch grup użytkowników.

## Problem (bez zmian)

Zanim firma zapłaci nowemu dostawcy, ktoś powinien sprawdzić, z kim ma do czynienia: Białą listę VAT, KRS, CRBR i listy sankcyjne.
Ręcznie trwa to długo, więc często się tego nie robi. Skutki bywają poważne: solidarna odpowiedzialność za VAT dostawcy, wydatek
poza kosztami podatkowymi, płatność dla podmiotu w upadłości albo na liście sankcyjnej.

## Co zmieniamy

### 1. Agent prowadzi dochodzenie, a nie odpala stałą listę zapytań

Wersja 1 miała jedno narzędzie, które za każdym razem wykonywało ten sam łańcuch zapytań. Teraz agent ma osobne narzędzie dla każdego
rejestru i sam decyduje, co sprawdzić dalej, na podstawie tego, co znalazł:

- firma ma numer KRS → pobiera odpis; to spółka → sprawdza CRBR; zna osoby → sprawdza je na liście sankcyjnej;
- prezes zasiada w zarządzie spółki w upadłości → otwiera osobną sprawę tej spółki, bada ją i uwzględnia jej werdykt;
- nazwisko obcego pochodzenia → sprawdza warianty transliteracji.

Fakty trafiają do **teczki sprawy** z identyfikatorem, źródłem i datą. Agent cytuje je w raporcie, a program sprawdza każdy cytat.

**Granice pilnuje kod, nie prompt:**

- obowiązkowe minimum (np. sankcje dla firmy, zarządu i beneficjentów) – bez niego nie ma werdyktu,
- budżet zapytań na sprawę i limit głębokości powiązań,
- zgoda użytkownika przed sprawdzaniem kolejnych firm powiązanych (human-in-the-loop),
- werdykt nadal liczą reguły w C#. Model go tłumaczy, ale nie ustala.

### 2. Poziom kontroli dobrany do sytuacji

Podejście oparte na ryzyku, jak środki bezpieczeństwa finansowego w AML:

| Poziom | Kiedy | Zakres |
|---|---|---|
| Szybka kontrola płatności | stały kontrahent, kwota poniżej 15 000 zł | Biała lista i rachunek |
| Standardowa weryfikacja | nowy kontrahent albo kwota od 15 000 zł (program podnosi poziom sam) | + KRS, CRBR, sankcje |
| Wzmożona weryfikacja | duży lub długi kontrakt, sygnały ostrzegawcze | + powiązania całego zarządu |

### 3. Ocena uzasadniona przepisami (RAG)

Baza wiedzy ze streszczeniami przepisów i procedur (art. 96b VAT, art. 117ba Ordynacji podatkowej, art. 15d CIT, ZAW-NR, split payment,
Prawo upadłościowe, KSH, ustawa o rachunkowości, AML/CRBR, sankcje UE i MSWiA, wskazówki MF o należytej staranności).
Każde ustalenie dostaje podstawę prawną, a użytkownik może dopytać o skutki prawne.

### 4. Zasada czterech oczu

Raport Śledczego sprawdza osobny agent – Recenzent – bez dostępu do rejestrów, tylko na podstawie teczki.
Program dodatkowo wykrywa cytaty bez pokrycia i niezgodny werdykt. Uwagi wracają do Śledczego, który poprawia odpowiedź.

## Użytkownicy

| Grupa | Co dostaje |
|---|---|
| **Księgowa, dział zakupów** | aplikacja webowa: pole NIP, przebieg dochodzenia na żywo, raport prostym językiem, eksport dokumentacji weryfikacji (dowód należytej staranności) |
| **Compliance, prawnik** | ten sam raport w wariancie z terminologią i pełną podstawą prawną (`Agent:Audience=Compliance`) |
| **Deweloper (ERP, procesy zakupowe)** | serwer MCP `rejestry-pl` (narzędzia, zasoby, szablony promptów) i Skill `dudi-weryfikacja` dla agentów kodujących |

## Najważniejsze scenariusze

1. **Czy mogę zapłacić tę fakturę?** – NIP, rachunek i kwota → szybka kontrola, a przy kwocie od 15 000 zł standardowa; skutki i ZAW-NR przy rachunku spoza listy.
2. **Nowy dostawca, duży kontrakt** – wzmożona weryfikacja z badaniem powiązań osobowych.
3. **Dlaczego takie ryzyko? Co mi grozi?** – wyjaśnienie z cytatem przepisu.
4. **Integracja z ERP** – system zakupowy woła serwer MCP przed zatwierdzeniem płatności i blokuje płatność przy werdykcie KRYTYCZNE.

## Zakres i ograniczenia

- Tylko polskie podmioty i bezpłatne, publiczne źródła. Biała lista VAT i KRS – prawdziwe API, lista sankcyjna UE – oficjalny plik CSV.
- **CRBR nie ma publicznego API**, a **publiczny KRS maskuje imiona i nazwiska** – na prawdziwych danych te punkty są „NIE SPRAWDZONO”
  z linkiem do ręcznej weryfikacji. Pełne dochodzenie z powiązaniami pokazujemy na symulowanej bazie (fikcyjne firmy).
- Lista sankcyjna MSWiA i CEIDG (jednoosobowe działalności) – na razie ręcznie.
- Baza przepisów to streszczenia, nie teksty urzędowe. Przy decyzjach z istotnymi skutkami agent zaleca konsultację.
- Nie oceniamy zdolności kredytowej i nie podejmujemy decyzji za użytkownika.

## Jak to się mapuje na wymagania przedmiotu

| Wymaganie | Gdzie |
|---|---|
| Agent i model | Microsoft Agent Framework (`ChatClientAgent`), DeepSeek-V3.1 z PCSS, warstwowe prompty |
| Tool calling | 9 narzędzi dochodzenia, sekwencje zależne od wyników, budżet, obsługa błędów |
| MCP | serwer `rejestry-pl` (Tools, Resources, Prompts), agent jako klient MCP |
| Skills | 4 procedury ładowane na żądanie (`AgentSkillsProvider`) + Skill dla deweloperów |
| RAG | baza przepisów z wyszukiwaniem BM25 i opcjonalnymi embeddingami, cytaty [P:id] |
| Multi-agent | Śledczy i Recenzent (jedyna rola, która wnosi coś nowego) |
| Ewaluacja | testy reguł i dochodzenia, walidator cytatów, scenariusze trajektorii w `eval/cases.md` |
| Bezpieczeństwo | least privilege (model nie podaje URL-i ani numerów KRS), human-in-the-loop, dane z rejestrów jako dane, nie polecenia |
