---
name: badanie-powiazan
description: Badanie powiązań osobowych kontrahenta – w jakich innych firmach zasiadają członkowie zarządu i czy te firmy są ryzykowne. Użyj, gdy użytkownik pyta o powiązania, o osobę z zarządu lub beneficjenta, albo gdy kontrahent ma sygnały ostrzegawcze.
---

# Badanie powiązań

## Kroki

1. Upewnij się, że sprawa kontrahenta ma `krs_odpis` – stąd bierzesz zarząd. Zamaskowanych danych (gwiazdki) nie da się sprawdzić – powiedz to.
2. Dla każdej osoby z zarządu (albo wskazanej przez użytkownika): `powiazania_osoby`.
3. Wybierz firmy powiązane do zbadania, zaczynając od najbardziej podejrzanych (nazwa z „w likwidacji”, ta sama branża, ten sam adres).
   Program pozwala zbadać najwyżej 3 firmy z jednej sprawy bez zgody użytkownika i najwyżej 2 poziomy w głąb.
4. Każdą wybraną firmę badaj w osobnej sprawie: `rozpocznij_sprawe(nip, sprawaNadrzedna=…)`, `biala_lista`, `krs_odpis`, `ocen_ryzyko`.
5. Na koniec ponownie `ocen_ryzyko` sprawy głównej – werdykty firm powiązanych wpływają na jej ocenę.
6. W odpowiedzi pokaż łańcuch: osoba → firma powiązana → jej werdykt i najważniejsze ustalenie, z identyfikatorami faktów.

## Warunki zatrzymania

- Więcej niż 3 firmy powiązane: zbadaj najważniejsze, a o resztę zapytaj użytkownika.
- Limit głębokości: firm z trzeciego poziomu już nie badaj, wymień je jako niezbadane.
