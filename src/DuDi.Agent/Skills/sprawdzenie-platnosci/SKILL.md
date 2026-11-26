---
name: sprawdzenie-platnosci
description: Szybka kontrola przed zapłatą faktury – czy rachunek jest na Białej liście i co grozi przy płatności powyżej 15 000 zł. Użyj, gdy użytkownik pyta, czy może zapłacić fakturę, podaje numer rachunku lub kwotę albo pyta o split payment lub ZAW-NR.
---

# Sprawdzenie płatności

## Kroki

1. Ustal z wiadomości NIP, numer rachunku i kwotę brutto. Nie wymyślaj brakujących danych.
2. Poziom kontroli:
   - `szybki` – stały kontrahent i kwota poniżej 15 000 zł (program sam podniesie poziom, jeśli kwota przekroczy próg),
   - `standard` – nowy kontrahent albo kwota nieznana.
3. `rozpocznij_sprawe` z rachunkiem i kwotą, potem `biala_lista` (sprawdza też rachunek), potem `ocen_ryzyko`.
4. Jeśli rachunku NIE MA na Białej liście:
   - kwota od 15 000 zł: wyjaśnij skutki (solidarna odpowiedzialność za VAT, wyłączenie z kosztów) – użyj `szukaj_przepisu`
     i cytuj [P:op-117ba] oraz [P:cit-15d];
   - zalecenie: poproś kontrahenta o rachunek z Białej listy albo zapłać w split payment; jeśli przelew już poszedł –
     zawiadomienie ZAW-NR w ciągu 7 dni ([P:zaw-nr]);
   - kwota nieznana: zapytaj o kwotę, bo od niej zależą skutki prawne.
5. Jeśli rachunek jest na liście i status VAT czynny – krótko potwierdź z identyfikatorami faktów.

## Zasady

- Nie mów, że płatność „jest bezpieczna” – mów, co sprawdzono i czego nie.
- Gdy Biała lista nie odpowiedziała, rachunek jest NIE SPRAWDZONY – zalecaj ponowienie przed zapłatą.
