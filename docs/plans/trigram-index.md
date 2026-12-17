# Indeks trigramowy w tle

Status: plan, nic nie zaimplementowane.

Cel: przy setkach repozytoriów lub dużych repozytoriach wyniki wyszukiwania treści mają się pojawiać od razu, zamiast uruchamiać `git grep` w każdym repozytorium przy każdym zapytaniu. Indeks jest **opcjonalny i domyślnie wyłączony**: bez włączenia opcji aplikacja działa dokładnie jak dziś.

## Jak to działa

Trigram to każdy ciąg 3 kolejnych znaków (`OldLogger` → `Old`, `ldL`, `dLo`, `Log`, `ogg`, `gge`, `ger`).

1. **Budowa indeksu (w tle):** dla każdego pliku zapisujemy, jakie trigramy zawiera. Powstaje mapa trigram → lista plików (posting list).
2. **Zapytanie:** z wyrażenia wyciągamy trigramy, które muszą wystąpić, i bierzemy część wspólną ich list. Zostaje kilku–kilkunastu kandydatów.
3. **Weryfikacja:** tylko kandydaci są naprawdę przeszukiwani, co daje dokładne trafienia z numerem linii i kolumną.

Wzorem jest Zoekt (wyszukiwarka kodu Sourcegraph, oparta na pomysłach Google Code Search). Plan zakłada własną, prostszą implementację w C#. Uruchamianie Zoekta jako zewnętrznego procesu to alternatywa, opisana na końcu.

## Opcja w ustawieniach

- W **Settings → Search** nowe pole wyboru „Index repositories for faster search” (`Settings.UseSearchIndex`, domyślnie `false`).
- Indeks powstaje i jest aktualizowany **tylko gdy opcja jest włączona**.
- Włączenie: start budowy w tle dla wszystkich repozytoriów z listy, z postępem widocznym w pasku stanu („Indexing 12 / 340 repositories…”).
- Wyłączenie: zatrzymanie indeksowania i pytanie, czy usunąć pliki indeksu z dysku (z podaniem ich rozmiaru).
- Opcjonalnie w drugim kroku: pole „Index” przy każdym repozytorium w Settings → Repositories, żeby indeksować tylko wybrane (np. duże) repozytoria.
- W palecie poleceń: „Rebuild search index” i „Show index status”.
- W ustawieniach informacja o rozmiarze indeksu i czasie ostatniej aktualizacji.

## Zakres

- Tylko tryb **Content** (i w przyszłości **Symbols**, patrz [symbol-search.md](symbol-search.md)). Commits i History zostają przy gicie.
- Indeksowana jest treść zacommitowana: gałąź wybrana do wyszukiwania albo `HEAD` dla working tree.
- Pomijane są pliki binarne i większe niż ustalony limit (np. 1 MB), tak jak robi to Zoekt.

## Przechowywanie

- Katalog: `%LOCALAPPDATA%\GitCodeSearch\index\<hash ścieżki repozytorium>\`.
- Jednostką jest **blob gita** (hash treści), nie ścieżka: ten sam plik w wielu gałęziach i commitach jest indeksowany raz.
- Dla każdego zaindeksowanego commita: lista (ścieżka → blob) z `git ls-tree -r`.
- Posting listy jako posortowane identyfikatory blobów, kodowane różnicowo (delta + varint), w segmentach. Nowe bloby trafiają do nowego segmentu; okresowe scalanie segmentów.
- Treść blobów czytana przez jeden proces `git cat-file --batch` na repozytorium.

## Aktualność indeksu

- Przy starcie i przed każdym wyszukiwaniem: `git rev-parse` szukanej gałęzi porównany z zaindeksowanym commitem.
- Jeśli commit się zmienił: to wyszukiwanie idzie przez `git grep` (wyniki zawsze poprawne), a w tle indeksowane są tylko nowe bloby (przyrostowo, po hashu).
- **Working tree:** pliki zmienione i nieśledzone (`git status --porcelain`) są wyłączone z wyników indeksu i przeszukiwane bezpośrednio przez `git grep` z ich ścieżkami. Wyniki obu źródeł są łączone.
- Opcjonalnie: FileSystemWatcher na `.git/HEAD` i `.git/refs`, żeby aktualizować indeks zaraz po commicie lub fetchu.

## Zapytania

- **Tekst dosłowny:** trigramy wprost z tekstu. Krótszy niż 3 znaki → `git grep`.
- **Regex:** z wyrażenia wyciągane są dosłowne fragmenty, które muszą wystąpić (np. `Old\w+Logger` → `Old`, `Logger`). Brak takich fragmentów (np. `.*`, `\w+`) → `git grep`.
- **Wielkość liter:** indeks przechowuje trigramy po sprowadzeniu do małych liter; dokładne dopasowanie z uwzględnieniem wielkości liter robi weryfikacja.
- **Whole word i filtr plików:** stosowane podczas weryfikacji.
- Weryfikacja musi dawać **te same wyniki co `git grep`** (fixed strings, PCRE, ignore case, word regexp, kolumna w bajtach przeliczona jak w `FileContentSearchProvider`). Różnice między PCRE a regexem .NET to główne ryzyko; pokrywają je testy porównawcze.
- Licznik dla nieaktywnych repozytoriów też może korzystać z indeksu.

## Kroki

Każdy krok to osobny commit. Build ma przejść bez nowych ostrzeżeń analizatora.

1. **Trigramy i posting listy w pamięci:** wyciąganie trigramów, przecinanie list, kodowanie delta + varint. Testy jednostkowe.
2. **Planer zapytań:** tekst i regex → wymagane trigramy albo decyzja „użyj `git grep`”. Testy tabelaryczne.
3. **Czytanie z gita i format na dysku:** `git ls-tree -r`, `git cat-file --batch`, segmenty, przyrostowe dokładanie blobów, scalanie. Testy na `TemporaryGitRepository` (nowy commit indeksuje tylko nowe bloby, druga gałąź współdzieli bloby).
4. **`IndexedSearchProvider`:** kandydaci → weryfikacja → `FileContentSearchResult`. Testy porównawcze: te same zapytania przez indeks i przez `FileContentSearchProvider` dają identyczne wyniki (tekst, regex, wielkość liter, whole word, filtr plików, gałąź).
5. **Working tree:** łączenie wyników indeksu z `git grep` dla plików zmienionych i nieśledzonych. Testy z niezacommitowanymi zmianami.
6. **Opcja i usługa w tle:** `Settings.UseSearchIndex`, pole w Settings → Search, kolejka indeksowania z anulowaniem, postęp w pasku stanu, polecenia w palecie, usuwanie indeksu po wyłączeniu.
7. **Pomiary:** porównanie czasu wyszukiwania z indeksem i bez na dużym zestawie repozytoriów; czas i rozmiar budowy indeksu. Na tej podstawie decyzja o domyślnym limicie rozmiaru pliku.
8. **README:** opis opcji, kiedy warto ją włączyć, ile miejsca zajmuje indeks.

## Koszty i ryzyka

- **Miejsce na dysku:** indeks bywa porównywalny z rozmiarem kodu. Dlatego opcja jest domyślnie wyłączona i pokazuje rozmiar.
- **Czas pierwszej budowy:** przy setkach repozytoriów kilka–kilkanaście minut w tle; w tym czasie wyszukiwanie działa przez `git grep`.
- **Zgodność wyników z `git grep`:** wymaga starannych testów porównawczych.
- **Złożoność:** to osobny silnik wyszukiwania; ma sens tylko przy wielu lub dużych repozytoriach.

## Alternatywa: Zoekt jako zewnętrzny proces

Zamiast własnego indeksu można uruchamiać `zoekt-git-index` i `zoekt-webserver` (Go) i pytać ich JSON API. Mniej własnego kodu i sprawdzony silnik, ale dodatkowa zależność do instalacji, osobny proces do zarządzania i inna składnia zapytań niż w `git grep`.
