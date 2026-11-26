# Baza wiedzy DuDi – przepisy i procedury weryfikacji kontrahentów

> Streszczenia przepisów przygotowane na potrzeby agenta (stan na 2026-11). To nie jest tekst urzędowy –
> agent podaje link do źródła, a przy decyzji z istotnymi skutkami zaleca konsultację z księgowym lub prawnikiem.
> Format: `## identyfikator | tytuł`, metadane `Akt:`, `Artykuł:`, `Źródło:`, `Kody:` (kody ustaleń reguł DuDi), potem treść.

## vat-96b | Biała lista podatników VAT
Akt: Ustawa o podatku od towarów i usług
Artykuł: art. 96b
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20040540535
Kody: VAT_NOT_FOUND, VAT_NOT_ACTIVE, ACCOUNT_NOT_ON_WHITELIST
Szef Krajowej Administracji Skarbowej prowadzi elektroniczny wykaz podatników VAT (tzw. Biała lista). Wykaz obejmuje podmioty zarejestrowane jako podatnicy VAT czynni i zwolnieni, podmioty niezarejestrowane albo wykreślone z rejestru oraz podmioty przywrócone do rejestru. Dla każdego podmiotu wykaz zawiera m.in. nazwę, NIP, status, numer KRS i REGON, adres oraz numery rachunków rozliczeniowych i imiennych rachunków w SKOK. Wykaz można sprawdzić według stanu na wybrany dzień, także wstecz. Wydruk lub potwierdzenie sprawdzenia warto zachować w dokumentacji transakcji jako dowód należytej staranności.

## op-117ba | Solidarna odpowiedzialność za zapłatę na rachunek spoza Białej listy
Akt: Ordynacja podatkowa
Artykuł: art. 117ba
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU19971370926
Kody: ACCOUNT_NOT_ON_WHITELIST
Podatnik VAT, który zapłacił należność za transakcję o wartości przekraczającej 15 000 zł (limit z art. 19 Prawa przedsiębiorców) na rachunek inny niż rachunek dostawcy widniejący na Białej liście w dniu zlecenia przelewu, odpowiada solidarnie z dostawcą za jego zaległości w VAT – do wysokości podatku przypadającego na tę dostawę. Odpowiedzialności można uniknąć, jeśli w terminie 7 dni od zlecenia przelewu złoży się zawiadomienie ZAW-NR do naczelnika urzędu skarbowego właściwego dla dostawcy albo jeśli zapłata nastąpiła w mechanizmie podzielonej płatności (split payment).

## cit-15d | Wydatek nie w kosztach podatkowych przy rachunku spoza Białej listy
Akt: Ustawa o podatku dochodowym od osób prawnych (analogicznie art. 22p ustawy o PIT)
Artykuł: art. 15d
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU19920210086
Kody: ACCOUNT_NOT_ON_WHITELIST
Podatnik nie zalicza do kosztów uzyskania przychodów wydatku w części, w jakiej płatność za transakcję o wartości przekraczającej 15 000 zł została dokonana bez pośrednictwa rachunku płatniczego albo na rachunek dostawcy, którego nie ma na Białej liście w dniu zlecenia przelewu. Skutku tego można uniknąć, składając zawiadomienie ZAW-NR do naczelnika urzędu skarbowego właściwego dla dostawcy w terminie 7 dni od zlecenia przelewu. Jeżeli wydatek już zaliczono do kosztów, podatnik zmniejsza koszty albo zwiększa przychody w miesiącu zapłaty.

## zaw-nr | Zawiadomienie ZAW-NR – jak naprawić płatność na rachunek spoza listy
Akt: Procedura (Ordynacja podatkowa, ustawy o CIT i PIT)
Artykuł: art. 117ba § 3 Ordynacji podatkowej, art. 15d ust. 4 CIT
Źródło: https://www.podatki.gov.pl/vat/bezpieczna-transakcja/wykaz-podatnikow-vat/
Kody: ACCOUNT_NOT_ON_WHITELIST
Jeśli zapłata powyżej 15 000 zł poszła na rachunek, którego nie było na Białej liście, płatnik może w ciągu 7 dni od zlecenia przelewu złożyć zawiadomienie ZAW-NR do naczelnika urzędu skarbowego właściwego dla dostawcy (elektronicznie). Zawiadomienie chroni przed solidarną odpowiedzialnością za VAT dostawcy i przed wyłączeniem wydatku z kosztów podatkowych. Najlepiej jednak przed zapłatą poprosić kontrahenta o rachunek widoczny na Białej liście albo zapłacić w mechanizmie podzielonej płatności.

## vat-108a | Mechanizm podzielonej płatności (split payment)
Akt: Ustawa o podatku od towarów i usług
Artykuł: art. 108a
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20040540535
Kody: ACCOUNT_NOT_ON_WHITELIST
Mechanizm podzielonej płatności polega na zapłacie kwoty netto na rachunek rozliczeniowy dostawcy, a kwoty VAT na jego rachunek VAT. Jest obowiązkowy, gdy faktura dokumentuje transakcję o wartości brutto powyżej 15 000 zł i dotyczy towarów lub usług z załącznika nr 15 do ustawy (m.in. elektronika, stal, paliwa, usługi budowlane). Zapłata w tym mechanizmie zwalnia z solidarnej odpowiedzialności z art. 117ba Ordynacji podatkowej także wtedy, gdy rachunku nie ma na Białej liście.

## pp-19 | Limit płatności gotówkowych 15 000 zł
Akt: Ustawa – Prawo przedsiębiorców
Artykuł: art. 19
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20180000646
Kody:
Przedsiębiorca dokonuje lub przyjmuje płatności za pośrednictwem rachunku płatniczego, gdy jednorazowa wartość transakcji z innym przedsiębiorcą przekracza 15 000 zł albo równowartość tej kwoty, niezależnie od liczby płatności. Ten sam próg 15 000 zł jest progiem dla skutków płatności na rachunek spoza Białej listy (art. 117ba Ordynacji podatkowej, art. 15d CIT, art. 22p PIT).

## vat-88-3a | Faktury od podmiotu nieistniejącego lub niezarejestrowanego
Akt: Ustawa o podatku od towarów i usług
Artykuł: art. 88 ust. 3a pkt 1 lit. a, art. 96 ust. 9
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20040540535
Kody: VAT_NOT_FOUND, VAT_NOT_ACTIVE
Nabywca nie może odliczyć VAT z faktur wystawionych przez podmiot nieistniejący. Naczelnik urzędu skarbowego wykreśla podatnika z rejestru VAT m.in. wtedy, gdy podmiot nie istnieje, nie można się z nim skontaktować, deklaruje brak sprzedaży lub wystawia faktury dokumentujące czynności fikcyjne. Brak czynnego statusu VAT kontrahenta to sygnał ostrzegawczy w ocenie należytej staranności – przed transakcją warto wyjaśnić przyczynę i zachować wydruk statusu z Białej listy.

## vat-113 | Zwolnienie podmiotowe z VAT
Akt: Ustawa o podatku od towarów i usług
Artykuł: art. 113
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20040540535
Kody: VAT_EXEMPT
Podatnik, którego wartość sprzedaży w poprzednim roku nie przekroczyła 200 000 zł, może korzystać ze zwolnienia podmiotowego z VAT. Taki kontrahent wystawia faktury bez VAT, a nabywca nie odlicza podatku. Status „zwolniony” na Białej liście nie jest sam w sobie nieprawidłowością – trzeba tylko sprawdzić, czy faktura nie zawiera VAT, którego nabywca nie mógłby odliczyć.

## mf-nalezyta-starannosc | Należyta staranność w transakcjach – wskazówki Ministerstwa Finansów
Akt: Metodyka MF w zakresie oceny dochowania należytej staranności przez nabywcę towarów w transakcjach krajowych
Artykuł: metodyka (2018)
Źródło: https://www.podatki.gov.pl/vat/bezpieczna-transakcja/
Kody: YOUNG_COMPANY, LINKED_HIGH_RISK, VAT_NOT_ACTIVE, KRS_NOT_FOUND
Organy podatkowe oceniają, czy nabywca mógł wiedzieć, że uczestniczy w nieprawidłowej transakcji. Typowe działania weryfikacyjne: sprawdzenie statusu VAT i rejestracji (Biała lista, KRS lub CEIDG), sprawdzenie, czy osoba podpisująca umowę jest umocowana, zachowanie dokumentów potwierdzających weryfikację. Sygnały ostrzegawcze: krótki okres działalności kontrahenta, brak siedziby lub zaplecza, nietypowe warunki płatności (np. na rachunek innego podmiotu, zaliczki w gotówce), cena znacząco odbiegająca od rynkowej, powiązania osobowe z podmiotami nierzetelnymi. Im większe ryzyko, tym dokładniejsza powinna być weryfikacja – udokumentowana, z datą sprawdzenia.

## krs-jawnosc | Jawność KRS i znaczenie wpisów
Akt: Ustawa o Krajowym Rejestrze Sądowym
Artykuł: art. 8, art. 17
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU19970210094
Kody: KRS_NOT_FOUND, BANKRUPTCY, LIQUIDATION
Rejestr jest jawny, a każdy ma prawo dostępu do danych w nim zawartych przez Centralną Informację KRS. Od dnia ogłoszenia w Monitorze Sądowym i Gospodarczym nikt nie może zasłaniać się nieznajomością danych ogłoszonych w KRS. Dane wpisane do rejestru korzystają z domniemania prawdziwości. Spółka handlowa (np. sp. z o.o.) powstaje dopiero z chwilą wpisu do KRS, więc brak wpisu przy spółce to istotna nieprawidłowość.

## pu-upadlosc | Skutki ogłoszenia upadłości kontrahenta
Akt: Prawo upadłościowe
Artykuł: art. 75, art. 77, art. 79
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20030600535
Kody: BANKRUPTCY
Z dniem ogłoszenia upadłości upadły traci prawo zarządu majątkiem wchodzącym do masy upadłości – zarządza nim syndyk. Czynności prawne upadłego dotyczące mienia z masy upadłości są nieważne. Świadczenie spełnione do rąk upadłego po obwieszczeniu o ogłoszeniu upadłości nie zwalnia z obowiązku spełnienia go do masy upadłości, chyba że płacący nie wiedział o upadłości. W praktyce: płatności i umowy należy uzgadniać z syndykiem, a obwieszczenia sprawdzać w Krajowym Rejestrze Zadłużonych (krz.ms.gov.pl).

## ksh-274 | Spółka w likwidacji
Akt: Kodeks spółek handlowych
Artykuł: art. 274 (sp. z o.o.), art. 461 (spółka akcyjna)
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20000941037
Kody: LIQUIDATION
Spółka w likwidacji działa pod dotychczasową firmą z dodatkiem „w likwidacji”. Celem likwidacji jest zakończenie interesów bieżących, ściągnięcie wierzytelności, wypełnienie zobowiązań i upłynnienie majątku; nowe interesy likwidatorzy mogą podejmować tylko wtedy, gdy jest to potrzebne do ukończenia spraw w toku. Długoterminowa współpraca ze spółką w likwidacji jest więc ryzykowna – umowę i płatności warto uzgadniać z likwidatorem.

## uor-69 | Obowiązek złożenia sprawozdania finansowego do KRS
Akt: Ustawa o rachunkowości
Artykuł: art. 53 ust. 1, art. 69 ust. 1, art. 79
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU19941210591
Kody: FS_MISSING
Roczne sprawozdanie finansowe zatwierdza organ spółki najpóźniej 6 miesięcy od dnia bilansowego (przy roku kalendarzowym – do 30 czerwca), a kierownik jednostki składa je do KRS w ciągu 15 dni od zatwierdzenia. Niezłożenie sprawozdania jest przestępstwem zagrożonym grzywną lub karą ograniczenia wolności, a sąd rejestrowy może prowadzić postępowanie przymuszające. Brak sprawozdań za ostatnie lata to sygnał, że spółka może nie prowadzić działalności albo ukrywa swoją sytuację finansową.

## krs-24 | Postępowanie przymuszające i wykreślenie z KRS
Akt: Ustawa o Krajowym Rejestrze Sądowym
Artykuł: art. 24, art. 25a
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU19970210094
Kody: FS_MISSING
Jeżeli podmiot nie składa wymaganych dokumentów (np. sprawozdań finansowych), sąd rejestrowy wzywa go do tego, a po bezskutecznym wezwaniu może nałożyć grzywnę. Podmiot, który nie prowadzi działalności i nie ma majątku, może zostać wykreślony z rejestru w postępowaniu o rozwiązanie bez likwidacji.

## aml-58-crbr | Obowiązek zgłoszenia beneficjentów rzeczywistych do CRBR
Akt: Ustawa o przeciwdziałaniu praniu pieniędzy oraz finansowaniu terroryzmu
Artykuł: art. 58, art. 60, art. 153
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20180000723
Kody: CRBR_MISSING
Spółki jawne, komandytowe, komandytowo-akcyjne, z ograniczoną odpowiedzialnością, proste spółki akcyjne i akcyjne (z wyjątkiem spółek publicznych) zgłaszają do Centralnego Rejestru Beneficjentów Rzeczywistych informacje o swoich beneficjentach rzeczywistych – osobach fizycznych, które sprawują nad nimi kontrolę. Zgłoszenie składa się w terminie 14 dni od wpisu do KRS lub od zmiany danych. Za niedopełnienie obowiązku grozi kara pieniężna do 1 000 000 zł. Brak zgłoszenia utrudnia ustalenie, kto naprawdę stoi za kontrahentem.

## aml-beneficjent | Kim jest beneficjent rzeczywisty
Akt: Ustawa o przeciwdziałaniu praniu pieniędzy oraz finansowaniu terroryzmu
Artykuł: art. 2 ust. 2 pkt 1
Źródło: https://isap.sejm.gov.pl/isap.nsf/DocDetails.xsp?id=WDU20180000723
Kody: CRBR_MISSING, SANCTIONS_HIT
Beneficjentem rzeczywistym spółki jest osoba fizyczna, która sprawuje nad nią bezpośrednio lub pośrednio kontrolę – w szczególności posiada ponad 25% udziałów lub głosów albo w inny sposób wywiera decydujący wpływ. Jeżeli nie da się takiej osoby ustalić, za beneficjenta uznaje się osobę zajmującą wyższe stanowisko kierownicze (np. członka zarządu).

## ue-269-2014 | Sankcje UE: zamrożenie środków i zakaz ich udostępniania
Akt: Rozporządzenie Rady (UE) nr 269/2014 (oraz inne rozporządzenia sankcyjne UE)
Artykuł: art. 2
Źródło: https://eur-lex.europa.eu/legal-content/PL/TXT/?uri=CELEX:32014R0269
Kody: SANCTIONS_HIT
Zamraża się wszystkie środki finansowe i zasoby gospodarcze osób i podmiotów wymienionych w załączniku do rozporządzenia. Nie udostępnia się im – bezpośrednio ani pośrednio – żadnych środków finansowych ani zasobów gospodarczych. Zakaz obejmuje także podmioty, które są przez osobę z listy posiadane lub kontrolowane. Zapłata kontrahentowi z listy sankcyjnej (albo przez niego kontrolowanemu) może naruszać zakaz – płatność trzeba wstrzymać i skonsultować z compliance lub prawnikiem.

## pl-sankcje-2022 | Polska lista sankcyjna MSWiA
Akt: Ustawa z 13 kwietnia 2022 r. o szczególnych rozwiązaniach w zakresie przeciwdziałania wspieraniu agresji na Ukrainę oraz służących ochronie bezpieczeństwa narodowego
Artykuł: art. 2, art. 3
Źródło: https://www.gov.pl/web/mswia/lista-osob-i-podmiotow-objetych-sankcjami
Kody: SANCTIONS_HIT
Minister właściwy do spraw wewnętrznych prowadzi listę osób i podmiotów, wobec których stosuje się środki sankcyjne, w tym zamrożenie środków i wykluczenie z zamówień publicznych. Za naruszenie zakazów ustawa przewiduje administracyjne kary pieniężne. DuDi sprawdza automatycznie tylko skonsolidowaną listę UE – listę MSWiA trzeba na razie sprawdzić ręcznie.

## dudi-poziomy-kontroli | Poziomy kontroli kontrahenta w DuDi
Akt: Procedura DuDi (podejście oparte na ryzyku)
Artykuł:
Źródło:
Kody: YOUNG_COMPANY
DuDi stosuje trzy poziomy kontroli, podobnie jak uproszczone i wzmożone środki bezpieczeństwa finansowego w AML. Szybka kontrola płatności (Biała lista i rachunek) wystarcza przy drobnej płatności stałemu kontrahentowi. Standardowa weryfikacja (Biała lista, KRS, CRBR, sankcje) dotyczy nowych kontrahentów i płatności od 15 000 zł. Wzmożona weryfikacja dodaje powiązania osobowe całego zarządu – stosuje się ją przy dużych lub długoterminowych kontraktach i przy sygnałach ostrzegawczych.
