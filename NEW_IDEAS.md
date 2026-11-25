Najwięcej dadzą trzy rzeczy: otwieranie pliku od razu we właściwej linii, poprawne linki do serwisu zdalnego (adresy SSH, numer linii, Azure DevOps) i równoległe przeszukiwanie repozytoriów. Każda wymaga mało kodu.

Zanim zrobiłem listę, sprawdziłem, co aplikacja już ma. Te rzeczy pomijam, bo działają:

- wyszukiwanie w historii kodu i podgląd jej zmian w edytorze diff;
- grupowanie wyników po repozytorium i pliku;
- status repozytoriów i automatyczny `fetch`;
- jasny, ciemny i systemowy motyw;
- eksport do Markdown;
- nawigacja po trafieniach w podglądzie;
- skróty `Ctrl+Shift+F` (pole wyszukiwania) i `F8` (następny wynik);
- otwieranie repozytorium w Cursorze i w Windows Terminal.

## Nowe funkcje

1. **Otwieranie pliku od razu we właściwej linii.** „Open file” używa teraz `explorer "plik"`, więc numer linii przepada. Można wywołać `code -g plik:linia`, `cursor -g plik:linia` albo `devenv /edit`, z edytorem do wyboru w ustawieniach.
2. **Podgląd zmian dla wyników z komunikatów commitów.** Teraz jest tylko „View commit in remote repository”. Edytor diff Monaco już istnieje, więc wystarczy lista plików z `git show --name-status <hash>` i podgląd zmian każdego z nich.
3. **Blame w podglądzie:** autor, data i commit dla zaznaczonej linii (`git blame -L n,n --porcelain`). Do tego przejście z linii do wyszukiwania w historii kodu.
4. **Wyszukiwanie po nazwie pliku:** czwarty `SearchType` oparty na `git ls-files` albo `git ls-tree -r --name-only <branch>`.
5. **Wyszukiwanie w kilku gałęziach naraz.** `git grep` przyjmuje kilka rewizji, a parser już rozpoznaje prefiks `branch:`. Na liście wyników trzeba by pokazać, z której gałęzi jest trafienie.
6. **Zapisane wyszukiwania:** nazwa plus pełny zestaw opcji (tekst, filtr plików, gałąź, typ wyszukiwania, regex, autor). Uzupełniłyby obecną historię, która pamięta tylko tekst.
7. **Grupy repozytoriów** (np. „backend”, „narzędzia”), żeby jednym kliknięciem przełączać zestaw aktywnych repozytoriów.
8. **Uruchamianie z wiersza poleceń**, np. `GitCodeSearch.exe "fraza" --branch main --type history`. Przydałoby się do wpięcia w menu kontekstowe Eksploratora albo w zewnętrzne narzędzia IDE.
9. **Eksport do CSV.** Teraz dostępne są tylko formaty TXT i MD.
10. **Permalink do schowka:** link do linii na konkretnym commicie (`/blob/<sha>/plik#L123`), który nie przestaje działać po zmianach w gałęzi.

## Zmiany w interfejsie

1. **Opcja „Whole word”** (`git grep -w`) obok „Case sensitive” i „Regex”.
2. **Lepszy filtr plików.** Pozycje w liście są teraz wpisane na sztywno w `MainWindow.xaml`. Można by:
   - pozwolić edytować tę listę w ustawieniach;
   - zapamiętywać ostatnio użyte filtry;
   - podpowiadać wykluczenia, np. `:!**/bin/**` albo `:!*.min.js`.
3. **Filtry dla commitów:** zakres dat (`--since` / `--until`) i ścieżka, obok obecnego pola autora.
4. **Filtrowanie już pobranych wyników:** pole nad listą, które zawęża wyniki bez ponownego uruchamiania gita. Do tego sortowanie po repozytorium, ścieżce albo dacie.
5. **Linie kontekstu:** opcjonalnie 1–3 linie wokół trafienia (`git grep -C`), wyszarzone.
6. **Podświetlenie trafienia na liście wyników.** Kolumna i długość dopasowania są już liczone w `FileContentSearchResult`, ale lista ich nie używa.
7. **Panel podglądu obok listy** (podział okna) zamiast osobnego okna dialogowego. Pozwala przeglądać trafienia strzałkami.
8. **Postęp wyszukiwania w pasku stanu:** przeszukane repozytoria w formacie „3 z 25”, czas trwania i liczba wyników. Teraz widać tylko ścieżkę bieżącego repozytorium.
9. **Ikona typu pliku** zamiast samego koloru nazwy. Lista typów w `FileType` jest dość krótka, więc przy okazji można dodać więcej rozszerzeń.
10. **Spójne menu kontekstowe:**
    - „Open in Cursor” i „Open in Terminal” także na pojedynczym wyniku, a nie tylko w nagłówku grupy;
    - „Copy line” i „Copy permalink” na każdym wyniku.

## Zmiany w działaniu

1. **Równoległe przeszukiwanie repozytoriów.** `SearchEngine.SearchAsync` przeszukuje je po kolei, w pętli `foreach`. Kilka procesów gita naraz, z limitem współbieżności, wyraźnie skróci czas przy wielu repozytoriach. Wyniki trzeba wtedy wstawiać w stałej kolejności albo sortować w widoku.
2. **Poprawne adresy w serwisie zdalnym.** `RepositoryBranch.GetRemoteUrlAsync` obcina tylko końcówkę `.git`, a `FileContentSearchResult` zawsze buduje adres `/blob/<branch>/<path>`. Brakuje trzech rzeczy:
   - zamiany adresów SSH (`git@host:org/repo`, `ssh://...`) na HTTPS;
   - kotwicy linii `#L<line>`;
   - formatu Azure DevOps i GitLab (`?path=...&version=GB...`, `/-/blob/`). Wzorzec `TFS-\d+` w `InvalidBranchRegex` sugeruje, że używacie Azure DevOps.
3. **Limit wyników** (`git grep -m` albo globalny limit) z komunikatem „pokazano pierwsze N”. Chroni przed zawieszeniem interfejsu przy bardzo ogólnej frazie.
4. **Wolniejsze dodawanie wyników do listy.** Każdy wynik trafia do `ObservableCollection` osobno, co przy tysiącach wyników obciąża wątek interfejsu. Lepiej dodawać je paczkami co 50–100 ms.
5. **Sprawdzanie poprawności regexa przed startem.** Teraz błąd przychodzi dopiero z gita, osobno dla każdego repozytorium. Można też ostrzegać o różnicy między składnią PCRE (`git grep -P`) a .NET, której używa podświetlanie.
6. **Pamięć podręczna** dla adresów zdalnych i rozwiązanych gałęzi. Teraz każde kliknięcie „View in remote” uruchamia 2–3 procesy gita.
7. **Odświeżanie po `fetch`:** propozycja ponownego uruchomienia bieżącego wyszukiwania, jeśli `fetch` przyniósł zmiany w wybranej gałęzi.
8. **Ostrzeżenie o niezacommitowanych zmianach**, gdy wybrana jest konkretna gałąź, bo wyniki pochodzą wtedy z gita, a nie z dysku. Pomogłoby też jawne przełączanie „working tree” lub „HEAD” lub gałąź.
9. **Zapamiętywanie stanu okna:** rozmiar, pozycja, ostatni typ wyszukiwania i filtr. `SearchType` i `Pattern` mają teraz `[JsonIgnore]`, więc nie przetrwają restartu.
10. **Testy jednostkowe parserów** (`TryParseSearchResult` w trzech providerach) i budowania adresów. To najbardziej kruche miejsca, a projekt nie ma teraz żadnych testów.

Najlepszy stosunek efektu do pracy mają otwieranie pliku we właściwej linii, poprawne adresy w serwisie zdalnym i opcja „Whole word”. Każdą z nich da się zrobić w osobnym, małym PR. Równoległe wyszukiwanie da najwięcej przy dużej liczbie repozytoriów, ale wymaga więcej uwagi przy kolejności wyników i anulowaniu.