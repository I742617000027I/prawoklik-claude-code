<p align="center">
  <img src="docs/images/baner.png" alt="PrawoKlik dla Claude Code: menu folderu i terminal z podglądem wklejonych obrazów" width="100%">
</p>

<p align="center">
  <a href="../../releases/latest"><b>⬇️ Pobierz najnowszą wersję</b></a> ·
  <a href="#co-potrafi">Możliwości</a> ·
  <a href="#instalacja">Instalacja</a> ·
  <a href="#bezpieczeństwo">Bezpieczeństwo</a>
</p>

**PrawoKlik dla Claude Code** dodaje Claude Code do menu pod prawym przyciskiem myszy w Windows. Klikasz puste miejsce w folderze, wybierasz „Claude Code” i od razu pracujesz w tym folderze. Zrzuty ekranu wklejasz przez Ctrl+V, a ich miniatury widzisz jeszcze przed wysłaniem.

## Zobacz, jak to wygląda

<table>
  <tr>
    <td width="50%" align="center" valign="top"><b>Menu w folderze</b><br><br><img src="docs/images/menu.png" width="100%" alt="Menu folderu z pozycją Claude Code"><br><br>Jedna pozycja z ikoną, w osobnej sekcji menu</td>
    <td width="50%" align="center" valign="top"><b>Podgląd przed wysłaniem</b><br><br><img src="docs/images/przed.png" width="100%" alt="Trzy miniatury nad polem pisania"><br><br>Wszystkie wklejone obrazy obok siebie, z numerami</td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top"><b>Obrazy w rozmowie</b><br><br><img src="docs/images/po.png" width="100%" alt="Wysłana wiadomość z miniaturami i odpowiedź"><br><br>Miniatury zostają przy wysłanej wiadomości</td>
    <td width="50%" align="center" valign="top"><b>Kreator po polsku</b><br><br><img src="docs/images/pytanie.png" width="80%" alt="Pytanie kreatora o dyktowanie głosem"><br><br>Sześć krótkich pytań, reszta instaluje się sama</td>
  </tr>
</table>

<sub>Folder, wklejone obrazy i odpowiedź Claude na zrzutach są przykładowe.</sub>

## Co potrafi

### 🖱️ Otwiera Claude Code jednym kliknięciem
- działa w każdym folderze, także ze spacjami i polskimi literami w nazwie,
- od razu ustawia właściwy folder,
- może sam oznaczać kliknięty folder jako zaufany, żeby Claude o to nie pytał. Wybierasz to w kreatorze.

### 🔓 Pracuje bez ciągłego pytania o zgodę
- w kreatorze możesz wybrać **Pełny dostęp**. Claude sam zmienia pliki, uruchamia polecenia i pobiera z sieci to, czego potrzebuje,
- pełny dostęp działa tylko w oknach otwartych z menu folderu. Inne sesje Claude Code zostają bez zmian,
- Claude dostaje zasadę, żeby pracować w tle i nie zajmować myszy, klawiatury ani schowka. Jeśli bez tego się nie da, ma najpierw zapytać.

> [!TIP]
> Żeby zwolnić folder po pracy, wpisz `/exit` i zamknij okno. Instalator wyłącza w Claude Code skrót **←**, który przenosił rozmowę w tło i blokował folder. Włączysz go w `/config`, pozycja „← opens agents”.

### 🖼️ Pokazuje wklejone obrazy
- **Ctrl+V** wkleja zrzut z narzędzia Wycinanie (Win+Shift+S) i każdy inny skopiowany obraz,
- w jednej wiadomości możesz przeplatać tekst i obrazy; sprawdzone z dziesięcioma naraz,
- każda miniatura ma ramkę 4:3 i zachowuje proporcje obrazu.

> [!TIP]
> Schowek Windows pamięta tylko ostatni zrzut. Zrób zrzut, wklej go, poczekaj na napis `[Image #1]` i dopiero wtedy zrób następny.

### ⚙️ Instaluje i ustawia wszystko za Ciebie
- pobiera Claude Code, PowerShell 7 i terminal Noctty, jeśli ich brakuje,
- pyta o język, model, dyktowanie głosem, tryb pracy, wygląd i zaufanie do folderów,
- pomaga zalogować się do Claude w przeglądarce,
- pozwala później zmienić te ustawienia albo wszystko odinstalować.

### ⌨️ Przydatne skróty

| Skrót | Co robi |
|---|---|
| **Ctrl+V** | wkleja obraz lub tekst |
| **Ctrl+Shift+V** | wkleja sam tekst, natychmiast |
| **Win+Shift+S** | robi zrzut fragmentu ekranu |
| **Shift+Tab** | przełącza tryb pracy Claude |

## Instalacja

1. Otwórz [najnowsze wydanie](../../releases/latest) i pobierz plik `PrawoKlik-Claude-Code-Setup.exe` z sekcji **Assets**.
2. Uruchom go. Instalator nie ma płatnego podpisu cyfrowego, więc Windows może pokazać ostrzeżenie. Wybierz wtedy **Więcej informacji** → **Uruchom mimo to**.
3. Odpowiedz na kilka pytań i zaloguj się do Claude w przeglądarce.
4. Wejdź do dowolnego folderu, kliknij prawym przyciskiem puste miejsce i wybierz **Claude Code**.

Nowszą wersję instaluje się tak samo, bez odinstalowywania poprzedniej. Najpierw zamknij okna Claude Code otwarte z menu.

**Wymagania:** 64-bitowy Windows 10, internet i konto Claude z dostępem do Claude Code. Podgląd obrazów wymaga karty graficznej z OpenGL 4.3. Na Windows 11 program nie był sprawdzany.

## Bezpieczeństwo

- **Logowanie** odbywa się na stronie Claude w przeglądarce. Instalator nie widzi hasła.
- **Pobrane pliki** terminala i PowerShella są sprawdzane sumą kontrolną z GitHuba. Claude Code instaluje oficjalny skrypt Anthropic.
- **Terminal** instaluje się w najnowszej wersji. Gdy nie da się jej pobrać, instalator użyje kopii, którą ma w sobie.
- **Podgląd obrazów** czyta tylko obrazy wklejone do rozmowy i niczego nie wysyła do sieci.
- **Twój Windows Terminal** zostaje bez zmian.

> [!WARNING]
> **Pełny dostęp** wyłącza pytania o zgodę. Claude może wtedy zmienić lub usunąć każdy plik, do którego Ty masz dostęp, także poza klikniętym folderem. Ważne rzeczy trzymaj w kopii zapasowej. Przy pierwszym uruchomieniu Claude Code może poprosić o potwierdzenie: wybierz **Yes, I accept**.

> [!IMPORTANT]
> Pliki w zaufanym folderze mogą same uruchamiać polecenia. Jeśli często pobierasz cudze projekty, wybierz w kreatorze **Pytaj w każdym nowym folderze**.

## Podziękowania

Okno, w którym działa Claude Code, to **[Noctty](https://github.com/amanthanvi/noctty)**, darmowy terminal dla Windows, który tworzy [amanthanvi](https://github.com/amanthanvi). To dzięki niemu obrazy widać bezpośrednio w terminalu. Jeśli podoba Ci się ten podgląd, zostaw gwiazdkę także w [repozytorium Noctty](https://github.com/amanthanvi/noctty).

Noctty powstał na bazie terminala [Ghostty](https://github.com/ghostty-org/ghostty), który stworzył Mitchell Hashimoto wraz ze współtwórcami.

## Licencja

© 2026 Łukasz Walczyński. Program jest dostępny na otwartej [licencji MIT](LICENSE). Możesz go używać, kopiować, zmieniać i udostępniać dalej, także we własnych projektach. Zachowaj tylko informację o autorze i treść licencji. Program jest udostępniany bez gwarancji.

Zrobiłem to narzędzie dla siebie. Zrób własny fork i dostosuj je do swoich potrzeb.

To nieoficjalny dodatek, niezwiązany z firmą Anthropic. Claude i Claude Code są znakami Anthropic. Instalator zawiera terminal [Noctty](https://github.com/amanthanvi/noctty) na [licencji MIT](docs/Noctty-LICENSE.txt).

## Dla programistów

Instalator jest w C#, pozycja menu w C, a podgląd obrazów to dodatek do Claude Code w TypeScripcie. Do zbudowania potrzebny jest PowerShell 7; resztę skrypt pobiera sam.

```powershell
.\build.ps1
```

| Plik | Do czego służy |
|---|---|
| `src/Setup.cs`, `src/SetupForm.cs` | instalacja i kreator |
| `src/menu.c` | pozycja w menu folderu |
| `src/obrazy` | miniatury wklejonych obrazów |
| `test/Uruchom Sandbox.cmd` | próba instalatora w czystym Windows Sandbox |
| `test/Uruchom Sandbox bez logowania.cmd` | gotowe okno Claude Code do prób, bez konta |

Zmiany w kolejnych wersjach są w [wydaniach](../../releases), a ich opisy w `.github/release-notes/`.
