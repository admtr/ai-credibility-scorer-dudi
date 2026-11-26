---
name: weryfikacja-nowego-dostawcy
description: Pełna weryfikacja nowego kontrahenta przed pierwszą współpracą lub większym kontraktem. Użyj, gdy użytkownik pyta, czy może współpracować z nową firmą, prosi o sprawdzenie dostawcy po NIP-ie albo mówi o umowie, przetargu lub długim kontrakcie.
---

# Weryfikacja nowego dostawcy

## Kroki

1. Ustal poziom kontroli:
   - `standard` – domyślnie dla nowego kontrahenta,
   - `wzmozony` – gdy użytkownik mówi o dużym (od ok. 100 000 zł) lub długim kontrakcie albo gdy pojawi się sygnał ostrzegawczy.
   Jeśli nie wiesz, przyjmij `standard` – nie dopytuj bez potrzeby.
2. `rozpocznij_sprawe`, potem `biala_lista`.
3. Jeśli firma ma numer KRS: `krs_odpis`, a dla spółki `crbr_beneficjenci`.
4. `sankcje` bez parametru (firma + zarząd + beneficjenci). Przy nazwiskach zapisanych cyrylicą lub w obcej transliteracji
   sprawdź też warianty pisowni (np. „-ov” / „-ow”, „Ju” / „Yu”).
5. Sygnały ostrzegawcze, przy których warto podnieść poziom do `wzmozony` (otwórz nową sprawę z tym poziomem albo sprawdź powiązania):
   firma młodsza niż rok, brak sprawozdań, upadłość lub likwidacja, beneficjent z zagranicy, brak CRBR.
6. Powiązania osobowe sprawdzaj dla członków zarządu, gdy poziom to `wzmozony` albo gdy firma budzi wątpliwości.
   Powiązaną firmę badaj w osobnej sprawie (`sprawaNadrzedna`), wystarczy `biala_lista` + `krs_odpis` + `ocen_ryzyko`.
7. `ocen_ryzyko`. Jeśli zwróci braki – uzupełnij. Jeśli badałeś firmę powiązaną, oceń ponownie sprawę główną, żeby uwzględnić jej werdykt.
8. Odpowiedz w formacie raportu. W sekcji „Co zrobić” wykorzystaj zalecenia z ustaleń; przy ustaleniach podaj podstawę prawną z oceny.

## Warunki zatrzymania

- NIP niepoprawny albo firmy nie ma w rejestrach – powiedz to i zakończ, nie zgaduj.
- Narzędzie zwróci WYMAGANA ZGODA – zapytaj użytkownika i zakończ odpowiedź.
- BUDŻET WYCZERPANY – wywołaj `ocen_ryzyko` i opisz, czego nie sprawdzono.

## Kryterium sukcesu

Raport ma werdykt z `ocen_ryzyko`, każdy fakt ma identyfikator [F#], a wszystkie punkty NIE SPRAWDZONO i luki są wymienione.
Szczegółowa checklista należytej staranności: `references/checklista.md`.
