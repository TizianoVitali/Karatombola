# Verifica F4.2/F4.3 (2026-11-30)

Metodo: app Windows unpackaged avviata, finestra ridimensionata via Win32, screenshot in `Plan/screenshots/<pagina>_<tag>.png`.
Schermo di prova 1920x1200 px a 150% DPI (max 1280x800 DIP). Tag e DIP reali: `1024x600` = 1024x600 (minimo); `1280x720` = 1280x720; `maximized` = ~1295x767; `1440x900` = 1440x817 DIP e `1920x1080` = 1920x817 DIP (altezza limitata dall'area di lavoro, catturati con PrintWindow). 2560x1440 e 3840x2160 non verificabili su questo schermo.
Pagine: Main, Rules, Start, SongList, PlayBefore, PlayDuring, PlayLongTitle, History.

## Tabella pagina x dimensione
| Pagina | 1024x600 | 1280x720 | maximized | 1440x817 | 1920x817 |
|---|---|---|---|---|---|
| Main | OK (layout impilato, immagine piccola) | OK | OK | OK | OK (non esaminato in dettaglio) |
| Rules | OK (scroll) | OK | OK | OK | OK |
| Start | PROBLEMA P4 | PROBLEMA P5 | PROBLEMA P5 | PROBLEMA P5 | OK (copertine quadrate) |
| SongList | OK | OK | OK | OK | OK |
| PlayBefore | PROBLEMA P3 | PROBLEMA P3 | PROBLEMA P3 | PROBLEMA P3 | PROBLEMA P3 |
| PlayDuring | P1, P2, P3 | P1, P2, P3 | P1, P2, P3 | P1, P2, P3 | P1, P2, P3 |
| PlayLongTitle | P2 | P2 | OK (titolo corto) | non esaminato | non esaminato |
| History | P6 | P6 | P6 | P6 | P6 |

Il gradiente copre tutta la pagina ovunque; nessun overflow orizzontale; testi leggibili; "Esci" apre il dialogo "Uscire dalla partita?". Scorciatoie: Spazio (pausa/riprendi) OK, N (prossimo) OK, F11 (fullscreen 1920x1200 e ritorno) OK.

## Problemi (per gravita)
- **P0 BLOCCANTE (Windows unpackaged)**: gli asset Raw finiscono in `bin/.../win-x64/Resources/Raw/...` ma il codice li apre con `Raw/csv/k_80.csv` -> "Impossibile leggere la playlist" (SongList, PlayPage). Per testare ho copiato a mano `Resources/Raw` in `win-x64/Raw`. Fix: in `Karatombola.csproj` dare a `MauiAsset Include="Resources\Raw\**"` un `LogicalName="Raw/%(RecursiveDir)%(Filename)%(Extension)"` (o `Link`) coerente su Windows, oppure togliere il prefisso `Raw/` nelle 4 chiamate di `OpenAppPackageFileAsync` (`Utils/SongUtil.cs`, `Pages/PlayPage.xaml.cs`); verificare che su Mac funzioni lo stesso.
- **P1 PlayPage**: durata totale sempre `0:00` e cursore dello slider fisso a destra (tutta la barra) mentre il tempo corrente avanza. Il Maximum dello slider/`player.Duration` non viene letto (probabilmente letto prima che il player sia pronto). File: `Pages/PlayPage.xaml.cs` (timer/aggiornamento slider, impostare Maximum dopo il caricamento).
- **P2 PlayPage, titolo lungo**: il titolo che scorre viene ritagliato a ~metà larghezza (1280x720: taglio a x~1030 su 1900 di larghezza; 1024x600 a ~1470/1536) invece che alla larghezza del contenitore; l'inizio e' gia' scorso fuori. File: `Pages/PlayPage.xaml` (contenitore del titolo, HorizontalOptions/WidthRequest) e logica animazione in `PlayPage.xaml.cs`.
- **P3 PlayPage, barra superiore**: KARATOMBOLA, categoria, contatore N/90 e chevron "Esci" hanno contrasto bassissimo (quasi invisibili, specialmente "1/90"). Se voluto (stile tenue) alzare l'opacita'/colore; contatore poco leggibile. Inoltre il bottone "Ambo" e il microfono sono semitrasparenti ma coerenti. Anche la freccia indietro della Shell resta visibile nella title bar su Rules/Start/SongList/Play (duplica "Indietro"): valutare `Shell.NavBarIsVisible="False"` o `BackButtonBehavior`.
- **P4 StartPage a 1024x600 (layout 2x2)**: le copertine sono minuscole (~120 px) dentro riquadri molto larghi (pillole 700x130) con grandi margini vuoti: Aspect/altezza non legati alla cella. Il riquadro Disney e' piu' alto (e "Lista brani" piu' basso) delle altre tre: righe disallineate. File: `Pages/StartPage.xaml(.cs)`.
- **P5 StartPage 1280x720–1440x817**: copertine non quadrate: l'immagine quadrata e' centrata in un riquadro alto con bande vuote sopra/sotto; Disney di nuovo piu' alto (~12 px) delle altre, bottoni "Lista brani" Disney non allineati (font Disney, voluto, ma l'altezza no). File: `Pages/StartPage.xaml`.
- **P6 History (modal)**: colonne (ordine, numero, titolo) larghe a sinistra e meta' destra vuota; artista senza spazio dopo la virgola ("De Gregori,Lucio Dalla") mentre in PlayPage e' "De Gregori, Lucio Dalla" (stesso in SongList). Normalizzare la formattazione artista (`Models/Song.cs` o CSV). File: `Pages/ModalPage.xaml`.
- **P7 minori**: Main a 1280x720 immagine/bottoni centrati verticalmente ma con molto spazio vuoto sopra i bottoni (ok); click sul microfono apre il browser su YouTube (comportamento previsto). Icona play/pause: dopo Spazio l'icona non e' stata riesaminata.

## Fix suggeriti (riepilogo)
1. `Karatombola.csproj` / `SongUtil.cs` / `PlayPage.xaml.cs`: percorso asset Raw su Windows (P0).
2. `PlayPage.xaml.cs`: durata e Maximum slider (P1).
3. `PlayPage.xaml(.cs)`: larghezza contenitore titolo scorrevole (P2); contrasto barra superiore (P3).
4. `StartPage.xaml`: celle copertina con `AspectFit` e altezza uguale per tutte (inclusa Disney); a bassa risoluzione usare riquadri quadrati nel 2x2 (P4, P5).
5. `ModalPage.xaml`: colonne proporzionali; `Song.cs`: spazio dopo virgola nell'artista (P6).
6. `AppShell`/pagine: nascondere freccia Shell duplicata (P3).

## Esito re-verifica (screenshot `*_v2`, 1024x600 e maximized)
- P0: risolto (MauiAsset LogicalName nel csproj), asset caricati.
- P1 durata/slider: **risolto** - durata reale (es. 5:12), cursore a sinistra e avanza; Maximum riletto dal timer quando Duration > 0.
- P2 titolo lungo: **risolto** - label dentro ScrollView orizzontale (non interattivo), scorre su tutta la larghezza ("Cosa resterà degli anni '80" visibile fino al bordo destro).
- P3 barra superiore: **risolto** - opacita' 0.5, contatore FontLarge, chevron visibile. Freccia indietro Shell/title bar: **risolta** (Shell.NavBarIsVisible=False su tutte le pagine + `NavigationView.IsBackButtonVisible=Collapsed` in AppShell.xaml.cs, solo Windows).
- P4/P5 StartPage: **risolto** - copertine quadrate dimensionate su min(larghezza, altezza cella), bottoni "Lista brani" con stessa altezza e allineati (Disney incluso). A 1024x600 le copertine restano piccole (~90 DIP) perche' limitate dall'altezza del 2x2.
- P6 History: **risolto** - 4 colonne (ordine, numero, titolo, artista), artista con ", " anche in SongList.
- Non verificati: PlayLongTitle a maximized (titolo corto estratto), 1280x720/1440/1920.

## F7.5 — Revisione codice stile "Originale acceso + karaoke" (2026-12-01)
Solo revisione del codice, niente screenshot (richiesta utente). Build Windows 0 errori / 0 avvisi.
- OK: tutte le chiavi StaticResource/DynamicResource definite; tutte le immagini (anche `*_white.png`) presenti; handler e x:Name coerenti.
- Corretto: riga debug `KARA_NOPHOTO` rimossa da `Utils/SongUtil.cs`.
- Corretto: barra inferiore di PlayPage (colonne `Auto,*,Auto`, `pnl_playerHost` + `LayoutPlayer()`): bottone premio + "Annulla" non si sovrappongono più al mini-player.
- Corretto: `OnWinClick` abbassava il volume prima del controllo overlay già aperto.
- Corretto: Esc con overlay di conferma aperto = "No".
- Non verificato a schermo: da confermare nel test manuale dell'utente (F7.7).
