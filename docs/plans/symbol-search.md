# Wyszukiwanie po symbolach

Status: plan, nic nie zaimplementowane.

Cel: znajdować tylko definicje klas i metod, bez wystąpień w komentarzach i stringach. Na początek proste wzorce dla C# i TypeScript, bez pełnego parsera.

## Pomysł

Nowy, czwarty tryb **Symbols** (Alt+4 / Ctrl+4) obok Content, Commits i History. Użytkownik wpisuje nazwę (albo regex nazwy). Aplikacja buduje z niej wzorce deklaracji dla C# i TS i uruchamia `git grep --perl-regexp`, jak w trybie Content. Potem w .NET sprawdza każdą linię wzorcem języka danego pliku.

Wynik to zwykły `FileContentSearchResult`, więc bez zmian działają podgląd, Next/Prev, blame, otwieranie w edytorze i link do zdalnego repozytorium. Zaznaczona jest sama nazwa symbolu, nie cała linia.

## Dlaczego komentarze i stringi odpadają bez parsera

Każdy wzorzec zaczyna się od `^\s*`, a zaraz po nim musi być modyfikator, słowo kluczowe albo typ. Dlatego `// class Foo`, `/* … */`, `* Foo()` w XML-docu, `"class Foo"` czy `x = Foo(` nie mogą pasować. Wywołania `return Foo(`, `new Foo(`, `await Foo(` i `if (` wyklucza negatywny lookahead na słowa kluczowe.

**Znane ograniczenie:** przepuszczona zostanie linia wewnątrz wieloliniowego stringa (C# `@"…"` lub `"""…"""`, szablon TS w `` ` ``) albo komentarza `/* */`, jeśli zaczyna się dokładnie jak deklaracja. To rzadkie. Poprawką byłby później prosty lekser stanu linii.

## Wzorce (pierwsza wersja)

**C#** (`*.cs`):

- **typy:** atrybuty, potem modyfikatory, potem `class | struct | interface | enum | record [class|struct] | delegate …` i `NAZWA\b`;
- **metody i konstruktory:** modyfikatory, potem typ zwracany (nie słowo kluczowe), potem `NAZWA`, opcjonalnie `<…>`, potem `(`. Konstruktor to modyfikator i od razu `NAZWA(`. Funkcje lokalne łapie wariant bez modyfikatorów.

**TypeScript** (`*.ts`, `*.tsx`, `*.mts`, `*.cts`):

- **typy:** `[export] [default] [declare] [abstract] class | interface | enum | const enum | type | namespace NAZWA\b`;
- **funkcje:** `[export] [default] [async] function[*] NAZWA`;
- **funkcje strzałkowe:** `[export] const|let|var NAZWA [: typ] = [async] (…) =>` oraz `= function`;
- **metody klas:** modyfikatory (`public | private | static | async | get | set | override…`), potem `NAZWA [<…>](`. Bez modyfikatorów pasuje tylko wtedy, gdy linia kończy się na `{` lub `): typ {`, a nie na `;`. To odróżnia definicję od wywołania `foo(x);`.

## Kroki

Każdy krok to osobny commit. Build ma przejść bez nowych ostrzeżeń analizatora.

1. **`Search/Symbols/SymbolPatterns.cs`** (nowy plik)
   - Mapa rozszerzenie → język → lista wzorców ze wspólną grupą `(?<name>…)`.
   - Nazwa trafia do wzorca przez `Regex.Escape`, a w trybie Regex bez zmian. Granica słowa jest zawsze, więc przycisk Whole word jest w tym trybie wyłączony.
   - Tylko składnia wspólna dla PCRE i .NET, żeby te same teksty poszły do gita i do `Regex`.
   - Testy `SymbolPatternsTests`: tabela linii, które mają pasować, i takich, które nie mogą (komentarze, stringi, wywołania, `return`/`new`/`await`, `if (`).
2. **Zapytanie i provider**
   - Do `SearchType` dochodzi `Symbol = 3`, dopisane na końcu enuma.
   - `SymbolSearchProvider` dziedziczy po `FileContentSearchProvider`. W tym celu wyciągnąć do metod chronionych budowanie argumentów (wyrażenia `-e` i pathspec) oraz wyznaczanie kolumny i długości trafienia.
   - Do gita idzie jedno `-e` na każdy wzorzec (git łączy je przez OR). Pathspec to rozszerzenia obu języków, a jeśli użytkownik podał filtr plików, to jego filtr.
   - Przy parsowaniu linia odpada, jeśli wzorce języka jej pliku nie pasują. Inaczej kolumna i długość wynikają z grupy `name`.
   - Testy na `TemporaryGitRepository`: pliki .cs i .ts z deklaracjami, wywołaniami, komentarzami i stringami. Sprawdzają, że zostają tylko definicje i że kolumna wskazuje na nazwę. Do tego wyszukiwanie w gałęzi, regex nazwy i wielkość liter.
3. **UI**
   - Przycisk opcji „Symbols”, skróty Alt+4 i Ctrl+4, pozycja „Search symbols” w palecie poleceń.
   - Podpowiedź w polu: „Find class or method definitions”.
   - Filtr plików widoczny, pole autora ukryte, Whole word wyłączony.
4. **README:** krótki opis trybu i jego ograniczeń.

## Świadome uproszczenia w pierwszej wersji

- Licznik dla nieaktywnych repozytoriów (`git grep --count`) nie przechodzi przez filtr .NET. Może więc wyjść nieco za duży, gdy wzorzec C# trafi w plik TS albo gdy filtr plików obejmuje inne języki.
- Bez właściwości, pól i zdarzeń: tylko typy i metody.
- Deklaracja rozbita na kilka linii (np. modyfikatory w osobnej linii) zostanie znaleziona tylko wtedy, gdy nazwa i `(` lub słowo kluczowe typu są w jednej linii. To typowy przypadek.
- JS (`*.js`, `*.jsx`) dałoby się dodać prawie za darmo tymi samymi wzorcami co TS. Na razie pominięty.
