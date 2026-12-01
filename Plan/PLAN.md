# Karatombola — Piano di revisione

> Documento vivo: aggiornare le checkbox a ogni task completato, così il lavoro si può riprendere in qualsiasi momento.
> Legenda: `[ ]` da fare · `[~]` in corso · `[x]` fatto · `[-]` scartato
> Ultimo aggiornamento: 2026-11-30

---

## 1. Come funziona il programma (analisi)

**Stack:** .NET MAUI (net9.0), `Plugin.Maui.Audio` per l'audio, `CsvHelper` per leggere le playlist.

**Dati**
- `Resources/Raw/csv/k_80.csv`, `k_2000.csv`, `k_disney.csv`: 90 righe ciascuno (`Title,Artist,FileName`). La riga N (1–90) è il "numero" della tombola.
- `Resources/Raw/songs/<categoria>/*.mp3`: 90 brani per categoria + `countdown.mp3`.
- La categoria `'90` esiste solo come copertina, è disabilitata (manca `k_90.csv`).

**Flusso**
1. `MainPage` → "Inizia!" → `StartPage` (4 copertine + "Lista brani") oppure "Regole" → `RulesPage`.
2. Click copertina → `new PlayPage(StyleId)`: lo `StyleId` (= `x:Name` del bottone) decide CSV e cartella mp3. `SongUtil.ReadSongList` carica il CSV in un dizionario **statico** `int → Song`.
3. "INIZIAMO!" → countdown 3‑2‑1 con `countdown.mp3` → `DrawSong()`.
4. `DrawSong()`: estrae un numero 1–90 non ancora uscito, mostra titolo/artista (titolo lungo = animazione scorrevole), riproduce l'mp3 e aggiorna lo slider ogni 500 ms.
5. Comandi: play/pausa, prossimo (nuova estrazione), cronologia (`ModalPage`), microfono (apre ricerca YouTube "titolo karaoke"), slider per il seek.
6. Bottone vincita sequenziale Ambo → Terno → Quaterna → Cinquina → Karatombola (l'ultima chiude la partita). Abbassa il volume durante la conferma.
7. "Lista brani" → `SongListPage`: tabella dei 90 brani della categoria.

**Grafica attuale:** tutte le pagine usano misure assolute in DIP pensate per una TV ~2560×1440 (`HeightRequest="1403"`, `WidthRequest="2000/2500"`, font 120–200, `AbsoluteLayout` con coordinate proporzionali e valori >1 come `1.1`, `Margin="1100,0"`, spaziature negative nella Grid). Su un PC (tipicamente 1280×720–1920×1080 DIP) gli elementi escono dallo schermo, si sovrappongono o vengono tagliati.

---

## 2. Bug e lacune trovati

### Gravi
| ID | Dove | Problema | Effetto |
|----|------|----------|---------|
| B1 | `Utils/SongUtil.cs` | `ReadSongList` è `async void`: chi lo chiama non può attenderlo; il risultato finisce in un dizionario **statico** condiviso. | Comportamento dipendente dalla velocità di lettura (vedi B2). In `PlayPage` funziona solo perché il countdown di 3 s dà il tempo di caricare. |
| B2 | `Pages/SongListPage.xaml.cs` | `FillTable(SongUtil.songDictionary)` viene chiamato subito dopo `ReadSongList` senza attendere. | Primo accesso: `NullReferenceException` (crash). Accessi successivi: mostra la lista della **categoria aperta in precedenza**. |
| B3 | `Pages/PlayPage.xaml.cs` | Uscire ("Esci") durante il countdown non annulla nulla: dopo 3 s `DrawSong()` parte lo stesso. Nessun `OnDisappearing` che fermi l'audio. | La canzone parte su una pagina già chiusa e non si può più fermare. |
| B4 | `Resources/Raw/songs/k_2000/` | Il file di "Il mio giorno più bello nel mondo" ha il nome in Unicode NFD (`u` + accento combinante, creato su Mac), il CSV in NFC (`ù`). | Su Windows quel brano non viene trovato: l'estrazione mostra il titolo ma **non suona** (errore solo su Console). |
| B5 | `PlayPage.xaml.cs` `UpdateSliderAsync` / `OnNextClick` | Ogni Play/Next avvia un nuovo ciclo di aggiornamento senza fermare il precedente; il vecchio ciclo legge il campo `player` che nel frattempo punta a un altro player (o a uno già `Dispose`). | Cicli multipli in parallelo, slider che salta, possibili eccezioni su player disposto. |

### Medi
| ID | Dove | Problema |
|----|------|----------|
| B6 | `PlayPage.DrawSong` | Larghezza per l'animazione del titolo presa da `DeviceDisplay.MainDisplayInfo.Width` (pixel fisici dello **schermo**, non DIP della **finestra**): su PC con scaling o finestra non massimizzata il titolo lungo non scorre o scorre a sproposito. |
| B7 | `PlayPage.DrawSong` (ramo >90) | A fine estrazioni, "Daje" lascia la partita aperta ma "Prossimo" ripropone il dialogo all'infinito; `player.Dispose()` chiamato due volte. |
| B8 | `PlayPage` | Il player del countdown non viene mai rilasciato (sovrascritto da `DrawSong`). |
| B9 | `PlayPage` | A fine brano lo stato dei bottoni resta "pausa" anche se non suona più niente. |
| B10 | `PlayPage.OnSliderValueChanged` | Accede a `player` senza null‑check (eventi dello slider prima/dopo il player). |
| B11 | `Models/Song.cs` | `YTLink` non codifica il titolo (`&`, `?`, `#`, `/` rompono la ricerca). |
| B12 | `AppShell.xaml` / `MauiProgram.cs` | Le 5 pagine sono registrate come `ShellContent` (ma `PlayPage`/`SongListPage` non hanno costruttore senza parametri → crash se mai raggiunte via route) e `PlayPage` è registrata in DI senza essere usata. Codice morto/fuorviante. |
| B13 | `Karatombola.csproj` | `MauiAsset Include="Resources\Raw\**"` impacchetta anche i `.DS_Store`. Target net9.0 (fuori supporto) non compilabile con gli SDK installati (10/11). |

### Lacune funzionali (non bug)
| ID | Descrizione |
|----|-------------|
| L1 | Nessun "annulla" sulla vincita: un "Sì" per errore fa avanzare il premio senza poter tornare indietro. |
| L2 | Nessuna scorciatoia da tastiera su PC (Spazio = play/pausa, N/→ = prossimo, Esc = esci, F11 = fullscreen). |
| L3 | Nessun indicatore di quante estrazioni sono state fatte (c'è un `lbl_drawCounter` commentato). |
| L4 | La cronologia mostra numero e titolo nell'ordine di uscita, ma senza artista e senza la posizione di uscita (1ª, 2ª, …). |

---

## 3. Decisioni prese (risposte dell'utente, 2026-11-30)
- **Grafica:** layout **responsive** vero (Grid proporzionali + font che scalano con la finestra), non scala uniforme.
- **Piattaforme:** **Windows + Mac** (MacCatalyst). Rimuovere Android, iOS, Tizen.
- **.NET:** aggiornare a **.NET 10 LTS**.
- **Finestra:** su Windows avvio **massimizzato** + **F11** per fullscreen.
- Sicurezza: fuori ambito (gioco offline).

---

## 4. Linee guida grafiche da preservare (checklist UI)
Ogni pagina rifatta deve mantenere l'identità attuale:
- Sfondo: gradiente lineare `#FFF7AD` (offset 0.1) → `#FFA9F9` (1.0), sull'**intera pagina** (oggi è sul layout, quindi non copre tutta la finestra).
- Titoli: font `BriceBlack`, nero. Testi/bottoni: `DoyleRegular`. Categoria Disney: font `Disney`.
- Bottoni: bordo nero spesso, angoli arrotondati, sfondo giallo `#FFF7AD` / bianco / bianco semitrasparente `#58FFFFFF`. Bottone "Indietro"/"Chiudi": sfondo nero, testo `#FFD1C7`.
- Icone esistenti (`play.png`, `pause.png`, `next.png`, `playlist.png`, `microfono.png`, `up/down.png`) e copertine `cover_*.png` riutilizzate, non sostituite.
- Niente nuovi colori/font senza motivo; i valori ripetuti diventano stili/risorse condivise in `Styles.xaml`.

**Strategia responsive (comune a tutte le pagine)**
- Niente `AbsoluteLayout` con coordinate, niente `WidthRequest/HeightRequest` grandi fissi, niente margini/spaziature negative.
- `Grid` con righe/colonne `*` e `Auto`; `ScrollView` che riempie lo spazio residuo invece di `HeightRequest` fisso.
- Font scalati: un helper (`Utils/UiScale.cs`) calcola un fattore dalla dimensione della finestra (riferimento 1920×1080 DIP, clamp ~0.6–1.6) e aggiorna risorse dinamiche (`FontHero`, `FontTitle`, `FontLarge`, `FontBody`, `FontSmall`, `IconSize`, `ButtonPadding`…) su `Window.SizeChanged`; le pagine usano `{DynamicResource ...}`.
- Risoluzioni da verificare: 1280×720, 1366×768, 1440×900 (16:10), 1920×1080, 2560×1440, 3840×2160 (TV), finestra ridimensionata a mano.

**Risorse disponibili (create in F2, `Resources/Styles/Karatombola.xaml`, merged in `App.xaml`)**
- Risorse dinamiche (double, aggiornate da `Utils/UiScale.cs` su `Window.SizeChanged`; usare `{DynamicResource ...}`): `FontHero` (110), `FontTitle` (70), `FontLarge` (48), `FontBody` (30), `FontSmall` (22), `IconSize` (90), `CoverSize` (340), `ButtonBorder` (6). Thickness: `ButtonPadding` (28,14), `PagePadding` (48,32). Valori tra parentesi = fattore 1 a 1920x1080; fattore = clamp(min(W/1920,H/1080), 0.6, 1.6). `UiScale.Factor` per calcoli in codice.
- Brush statica: `PageGradient` (`{StaticResource PageGradient}`).
- Stili (`Style="{StaticResource ...}"`): `KaraPage` (ContentPage: gradiente, no navbar, PagePadding), `KaraTitle` e `KaraSubtitle` (Label BriceBlack), `KaraText` (Label DoyleRegular), `KaraButtonPrimary` (giallo), `KaraButtonSecondary` (bianco), `KaraButtonGhost` (#58FFFFFF), `KaraButtonBack` (nero), `KaraIconButton` (ImageButton IconSize x IconSize).
- Tema forzato chiaro (`UserAppTheme = Light` in `App()`).
- `PlayPage` espone `internal` `TogglePlayPause()`, `Next()`, `RequestExit()`, `IsModalOpen` (usati dalle scorciatoie in `Platforms/Windows/WindowsWindowSetup.cs`); in F3.B mantenere `btn_play`/`btn_pause`/`btn_next` e `OnBackClick`.

---

## 5. Task di sviluppo

Ogni task è scritto come brief autonomo per un agente. **Ordine obbligato:** F0 → F1 → F2 → F3 (le pagine di F3 possono andare in parallelo tra loro, toccano file diversi) → F4.
Modello suggerito per gli agenti: `sonnet` (task meccanici e ben delimitati). Nessun commit senza richiesta esplicita dell'utente; lavorare su un branch `revisione-2026` del repo `Karatombola/`.

### F0 — Setup progetto
- [x] **F0.1** Retarget `Karatombola.csproj` a `net10.0-maccatalyst` + `net10.0-windows10.0.19041.0` (solo su Windows), rimuovere android/ios/tizen; aggiornare pacchetti (`Plugin.Maui.Audio`, `CsvHelper`, `Microsoft.Extensions.Logging.Debug`) a versioni compatibili .NET 10. (Plugin.Maui.Audio 4.0.0, CsvHelper 33.1.0 — la 34.1.0 su nuget è un pacchetto diverso senza `CsvHelper.Configuration`, scartata; Logging.Debug 10.0.15)
- [x] **F0.2** Eliminare `Platforms/Android`, `Platforms/iOS`, `Platforms/Tizen`.
- [x] **F0.3** Escludere `.DS_Store` dagli asset (`<MauiAsset ... Exclude="**\.DS_Store" />`) e cancellarli dalla cartella `Resources`.
- [x] **F0.4** (B4) Rinominare il file NFD di "Il mio giorno più bello nel mondo" in NFC così che coincida col CSV; aggiungere controllo all'avvio/in debug che segnali FileName del CSV non trovati.
- [x] **F0.5** Verifica: `dotnet build -f net10.0-windows10.0.19041.0` senza errori.
- File: `Karatombola.csproj`, `Platforms/*`, `Resources/Raw/**`. Fatto quando: build Windows verde.

### F1 — Correzione logica (un solo agente, file condivisi)
- [x] **F1.1** (B1) `SongUtil.ReadSongList` → `static async Task<Dictionary<int, Song>> LoadAsync(string category)`; niente stato statico. Lanciare eccezione chiara se il CSV non ha 90 righe.
- [x] **F1.2** (B2) `SongListPage`: caricamento in `OnAppearing`/metodo async, con la lista della categoria corretta.
- [x] **F1.3** (B1/B3) `PlayPage`: caricare la playlist in modo atteso prima di abilitare "INIZIAMO!"; `CancellationTokenSource` per countdown ed estrazione; `OnDisappearing` ferma e rilascia l'audio.
- [x] **F1.4** (B5, B9, B10) Sostituire `UpdateSliderAsync` con un unico `IDispatcherTimer`; gestire `PlaybackEnded` (bottoni in stato "play"/fermo); null‑check su `player`; helper unico `StopAndDisposePlayer()`.
- [x] **F1.5** (B8) Rilasciare il player del countdown.
- [x] **F1.6** (B7) Fine 90 estrazioni: disabilitare "Prossimo", mostrare messaggio una sola volta, nessun doppio Dispose.
- [x] **F1.7** (B6) Animazione titolo basata sulla larghezza reale del contenitore (`Width` della pagina/label), ricalcolata su resize.
- [x] **F1.8** (B11) `Song.YTLink` con `Uri.EscapeDataString`; proprietà `string` non‑nullable inizializzate.
- [x] **F1.9** (B12) `AppShell`: lasciare solo `MainPage`; rimuovere registrazione DI inutile di `PlayPage`.
- [x] **F1.10** (L1) Vincita: tenere la storia dei premi assegnati e offrire "Annulla ultimo premio".
- [x] **F1.11** (L3) Contatore estrazioni "N/90" (stile tenue come `lbl_type`).
- File: `Utils/SongUtil.cs`, `Models/Song.cs`, `Pages/PlayPage.xaml.cs`, `Pages/SongListPage.xaml.cs`, `AppShell.xaml`, `MauiProgram.cs`. Fatto quando: build verde + scenari manuali di §6 punti 1–6 ok.

### F2 — Fondamenta grafiche (un agente)
- [x] **F2.1** `Utils/UiScale.cs` + aggancio in `App.CreateWindow` (`Window.SizeChanged`) che aggiorna le risorse dinamiche descritte in §4.
- [x] **F2.2** In `Resources/Styles/Styles.xaml`: stili condivisi `PageGradient` (brush), `KaraTitle`, `KaraButtonPrimary` (giallo), `KaraButtonSecondary` (bianco), `KaraButtonBack` (nero), `KaraIconButton`, che usano le risorse dinamiche.
- [x] **F2.3** Windows: finestra massimizzata all'avvio + F11 toggle fullscreen (lifecycle `ConfigureLifecycleEvents` → `AppWindow.SetPresenter`); dimensione minima finestra 1024×600. Mac: dimensione iniziale ragionevole + fullscreen nativo.
- [x] **F2.4** (L2) Scorciatoie tastiera su Windows: Spazio play/pausa, N/→ prossimo, Esc esci (con conferma), F11 fullscreen. (L'handler globale va qui; `PlayPage` espone i metodi.)
- File: `Utils/UiScale.cs` (nuovo), `App.xaml(.cs)`, `Resources/Styles/Styles.xaml`, `MauiProgram.cs`, `Platforms/Windows/*`. Fatto quando: build verde, stili presenti, nessuna pagina ancora modificata.

### F3 — Pagine responsive (3 agenti in parallelo, dopo F2)
Per tutte: applicare §4, usare solo gli stili di F2, nessun valore assoluto grande.
- [x] **F3.A — Home e menu:** `MainPage.xaml`, `StartPage.xaml`, `RulesPage.xaml`.
  - Main: titolo in alto, immagine a sinistra e bottoni a destra in Grid 2 colonne; sotto una certa larghezza si impilano.
  - Start: 4 copertine in Grid a 4 colonne uguali (`*`), copertina con `Aspect=AspectFit` e dimensione legata alla colonna; "Lista brani" sotto ognuna; "Indietro" in basso a sinistra sempre visibile.
  - Rules: testo in `ScrollView` che riempie lo spazio, larghezza massima leggibile (~1200 DIP) centrata.
- [x] **F3.B — Partita:** `PlayPage.xaml` (+ ritocchi in `.xaml.cs` solo per visibilità/animazione, dopo F1).
  - Grid a righe: barra superiore (KARATOMBOLA · tendina Esci · categoria · contatore) / area titolo+artista (`*`) / slider con tempi / riga comandi (cronologia, play‑pausa, prossimo) / riga in basso con bottone vincita a sinistra e microfono a destra.
  - "INIZIAMO!" e countdown centrati sull'intera area (overlay nella stessa cella).
  - Il pannello "Esci" diventa una barra a tutta larghezza senza `Margin` 1100.
- [x] **F3.C — Liste:** `SongListPage.xaml(.cs)`, `ModalPage.xaml(.cs)`.
  - SongList: sostituire i 270 `Label` creati in codice con `CollectionView` + `DataTemplate` (colonne #, Titolo, Artista), intestazione fissa, lista che riempie lo spazio.
  - Modal (cronologia): `CollectionView` senza `ScrollView` esterno (oggi annidati → problemi di scroll), mostrare ordine di uscita + numero + titolo + artista (L4); dimensioni relative.
- Fatto quando: build verde e la pagina è usabile senza tagli a tutte le risoluzioni di §4.

### F4 — Verifica finale (un agente)
- [ ] **F4.1** Build Windows ok (0 errori); Mac: da fare sul Mac.
- [x] **F4.2** Avviare l'app e catturare screenshot di ogni pagina a 1280×720, 1440×900, 1920×1080, 2560×1440 (ridimensionando la finestra via PowerShell/Win32), salvarli in `Plan/screenshots/`.
- [x] **F4.3** Controllo contro la checklist §4 e gli scenari §6; elenco differenze in `Plan/VERIFICA.md`.
- [ ] **F4.4** Test manuale dell'utente sulla TV.

### F5 — Redesign grafico (richiesta utente 2026-11-30: "funziona ma la grafica va aggiustata, libertà di riorganizzare pagine ed elementi; nella cronologia non serve il numero di estrazione")
Problemi osservati negli screenshot: grandi vuoti (Main, Play, History), elementi "galleggianti" non raggruppati, titolo partita allineato a sinistra con metà schermo vuota, barra superiore Play quasi invisibile e tendina "chevron" poco chiara (con bordo quadrato nero), copertine minuscole in 2×2 a 1024×600, cliccare la copertina per giocare non è evidente, Regole in font OpenSans (diverso dal resto), liste senza contenitore.

**Linguaggio comune (nuovo):** stile `KaraCard` (Border bianco semitrasparente, bordo nero, angoli 24, `CardPadding`), `KaraCaption` (BriceBlack piccolo grigio per intestazioni/info), `RowAltColor` per righe alterne. Contenuti raggruppati in card centrate con `MaximumWidthRequest` invece di elementi sparsi sui bordi. Ogni pagina secondaria ha in alto a sinistra "Indietro" (`KaraButtonBack`) sulla stessa riga del titolo, non in fondo.

- [x] **F5.A — Main, Start, Rules**
  - Main: composizione centrata verticalmente e orizzontalmente: a sinistra titolo KARATOMBOLA (grande) + sottotitolo breve ("La tombola musicale") + bottoni Inizia!/Regole impilati, a destra immagine; tutto il gruppo in una Grid centrata con MaximumWidthRequest ~1600, niente vuoti enormi. Stretto (<1100): impilato centrato.
  - Start: riga titolo "Scegli la playlist" con Indietro a sinistra; 4 card (`KaraCard`) uguali in 4 colonne sempre (anche a 1024: le card si restringono), ognuna: copertina quadrata (dimensione = min(larghezza card, altezza disponibile)), nome categoria (BriceBlack; Disney con font Disney), bottone "Gioca" (`KaraButtonPrimary`) e "Lista brani" (`KaraButtonGhost`/Secondary) a tutta larghezza della card. Copertina ancora cliccabile. '90 disabilitata con opacità ridotta e scritta "Presto".
  - Rules: titolo + Indietro in alto; testo in una `KaraCard` centrata (max ~1200) con scroll; font Doyle per il corpo, BriceBlack per i titoli di sezione (testo regole invariato).
- [x] **F5.B — Play**
  - Barra superiore: a sinistra bottone "Esci" (`KaraButtonBack`, con conferma esistente) — elimina chevron/pnl_exit; al centro "KARATOMBOLA · '80" in `KaraCaption` leggibile; a destra contatore "N/90" in un badge (piccola KaraCard).
  - Centro: una `KaraCard` grande centrata (max ~1500, larghezza ~85%) con: titolo brano (grande, centrato se entra, scorrevole se lungo), artista, slider con tempi ai lati, comandi (cronologia, play/pausa, prossimo) centrati sotto.
  - Fondo: bottone premio (Ambo…) + Annulla a sinistra, microfono a destra, allineati sulla stessa riga; microfono più grande e visibile.
  - Pre‑partita: "INIZIAMO!" centrato, countdown grande centrato; la card del brano nascosta finché non parte.
- [x] **F5.C — SongList, History**
  - SongList: Indietro + "Lista brani" + categoria sulla stessa riga in alto; tabella dentro `KaraCard` (max ~1500) con intestazioni `KaraCaption`, righe alternate `RowAltColor`, numero senza " -".
  - History (modale): **rimuovere la colonna ordine di estrazione (1ª, 2ª…)**; colonne Numero · Titolo · Artista in `KaraCard` centrata (max ~1300), intestazioni come SongList, ultimo brano estratto evidenziato in cima (ordine: più recente prima); "Chiudi" in alto a sinistra come gli altri Indietro.
- [-] **F5.D** Verifica screenshot a 1024×600 e massimizzato; iterare. (Interrotta: l'utente ha chiesto di scegliere un nuovo stile, vedi F6.)

### F6 — Scelta stile grafico (in corso)
Mockup HTML in `Plan/stili/`: `stili.html` (1–5), `stili-allegri.html` (6–10), `stili-karaoke.html` (11–15), `stili-neon.html` (2A–2E, varianti del neon preferito), `stili-originale.html` e `stili-originale-v2.html` (O1–O5, varianti dello stile originale con asset veri).
Decisioni utente (2026-12-01):
- Preferito finora tra i nuovi: "Neon karaoke night" (2); poi richiesta di varianti dello stile originale.
- **Gerarchia schermata di gioco:** titolo e artista sono i protagonisti (grandi, al centro); il player (cronologia, play/pausa, prossimo, barra del tempo) è secondario: compatto, in disparte (barretta in basso), ma sempre presente.
- [x] Utente sceglie lo stile → **"Originale acceso + karaoke"** (mockup: `Plan/stili/stili-acceso-karaoke.html`). Partita: **versione B (foto artista a destra) quando esiste la foto, altrimenti versione A (centrata)**. Per i Disney la "foto" è l'immagine del film.
- [x] Foto scaricate (2026-12-01, OK utente): `Resources/Raw/artists/<slug>.jpg`, fonte Deezer (artisti, match esatto sul nome) e Wikipedia it / copertina colonna sonora Deezer (film Disney). Manifest: `Plan/foto-artisti.json`; pagina di revisione: `Plan/revisione-foto.html`. Uso solo privato/offline (diritti delle foto di terzi).
  - Slug = nome del **primo** artista (prima virgola), normalizzato: rimuovi accenti (NFD, togli NonSpacingMark), minuscolo, ogni sequenza non `[a-z0-9]` → `_`, trim `_`. Es. "Lucio Dalla" → `lucio_dalla`, "Paola & Chiara" → `paola_chiara`.

#### Spec stile "Originale acceso + karaoke" (per gli agenti F7)
- **Sfondo tutte le pagine:** gradiente 135° `#FFE14D` 0% → `#FF8FD8` 60% → `#C77DFF` 100%.
- **Font:** Brice (`BriceBlack`) titoli; Doyle (`DoyleRegular`) testi; `Disney` per testi della categoria Disney.
- **Titolo "contornato" (`OutlinedLabel`, nuovo controllo riusabile):** testo bianco, contorno nero spesso (≈4 px a scala 1) e ombra nera piena spostata (≈6,6 px). In MAUI non c'è text-stroke: realizzarlo impilando in una Grid 8 copie nere spostate (contorno) + 1 copia nera spostata (ombra) + il testo bianco sopra. Proprietà: Text, FontSize, FontFamily, TextColor, StrokeColor, StrokeWidth, ShadowOffset.
- **Effetto karaoke sul titolo (`KaraokeLabel` o modalità di OutlinedLabel):** sopra il testo bianco, una seconda copia **gialla `#FFE14D`** ritagliata (Clip RectangleGeometry) la cui larghezza cresce da 0 al 100% in ~5 s quando parte il brano (riparte a ogni nuovo brano; si ferma in pausa se semplice). Deve convivere con lo scorrimento dei titoli lunghi già esistente.
- **Equalizzatore:** 3–5 barrette nere (BoxView, angoli 2) con altezza animata in loop sfasato mentre il brano suona; ferme in pausa.
- **Bottoni:** primario = pillola nera, testo giallo `#FFE14D` (Brice o Doyle); secondario = pillola bianca, bordo nero 3, testo nero (Doyle). "Esci"/"Indietro"/"Chiudi" = secondario.
- **Mini-player (secondario, sempre visibile):** pillola nera in basso al centro (~50% larghezza) con icone bianche `playlist_white.png`, `pause_white.png`/`play_white.png`, `next_white.png` (già create in `Resources/Images`), tempo corrente, barra sottile (traccia `#FFFFFF44`, avanzamento giallo), durata. Riga inferiore: bottone premio (primario, Brice) a sinistra · mini-player al centro · microfono (secondario rotondo) a destra.
- **Partita versione A (nessuna foto):** al centro titolo contornato+karaoke enorme con equalizzatore ai due lati, sotto l'artista (Doyle, nero, grande). Barra in alto: Esci (secondario) · "KARATOMBOLA · '80" (Brice, opacità 0.5) · badge "12/90" (primario piccolo).
- **Partita versione B (foto presente):** titolo/artista allineati a sinistra (colonna ~62%), equalizzatore sopra il titolo; a destra la foto ritagliata a **ellisse**, ruotata −12°, con anello nero (Ellipse stroke ~5). Il layout passa da A a B a ogni brano in base all'esistenza di `Raw/artists/<slug>.jpg` (FileSystem.OpenAppPackageFileAsync in try/catch → ImageSource.FromStream).
- **Countdown:** numero gigante contornato al centro. **Conferma vincita:** overlay in pagina (non DisplayAlert) con "Qualcuno ha fatto" (contornato) + pillola nera "AMBO?" gialla + bottoni Sì!/No; per Karatombola aggiungere la frase "Premendo Sì terminerai la partita".
- **Home:** "KARATOMBOLA" contornato enorme in alto, sottotitolo "la tombola musicale" (Brice piccolo), foto `img_home.png` in anello ellittico ruotato a sinistra, a destra Inizia! (primario grande) e Regole (secondario).
- **Scelta playlist:** titolo "Scegli la playlist" contornato + Indietro; 4 colonne: copertina **rotonda** con bordo nero e ombra piena, sotto Gioca (primario) e Lista brani (secondario); '90 opaca con "Presto".
- **Lista brani / Cronologia / Regole:** titolo contornato + Indietro/Chiudi; contenuto in **pannello nero arrotondato** (raggio ~22) con testo bianco Doyle; righe alterne `#FFFFFF14`; in cronologia l'ultimo estratto evidenziato giallo con testo nero. Regole: titoli di sezione gialli Brice, testo bianco.
- Gerarchia: titolo e artista protagonisti, player secondario (vedi sopra). Tutto scalato con `UiScale` / risorse dinamiche esistenti.

### F7 — Applicazione stile "Originale acceso + karaoke"
- [x] **F7.1** Fondamenta: risorse/stili in `Resources/Styles/Karatombola.xaml` (gradiente nuovo, bottoni pillola, pannello nero), controlli `Controls/OutlinedLabel` (+ karaoke) ed `Controls/Equalizer`, helper `SongUtil.GetArtistSlug` + caricamento foto.
- [x] **F7.2** PlayPage (A/B, mini-player, karaoke, equalizzatore, countdown, overlay vincita).
- [x] **F7.3** Home, Scelta playlist, Regole.
- [x] **F7.4** Lista brani, Cronologia.
- [x] **F7.5** Verifica e correzioni (2026-12-01; solo revisione del codice, l'utente non vuole screenshot). Rimossa riga debug `KARA_NOPHOTO`; barra inferiore PlayPage rifatta (`Auto,*,Auto` + `pnl_playerHost`/`LayoutPlayer()`) perché premio + Annulla si sovrapponevano al mini-player; volume che poteva restare a 0.3; Esc con overlay aperto = "No". Build Windows 0/0. Dettagli in VERIFICA.md.
- [x] **F7.5b** Feedback utente 2026-12-01: riscalatura al cambio monitor (scala da area client nativa + DPI via `XamlRoot.Changed`, ri-massimizza sul nuovo monitor; `UiScale.Changed`); titolo PlayPage 130→108; foto artista +17% e più a destra; nuova riga "Premi vinti" (pillole "AMBO 12/90", Annulla toglie l'ultima); bottoni Gioca/Lista brani Disney con font normale. Build 0/0, da provare a schermo.
- [x] **F7.5c** Feedback 2026-12-01: foto in ellisse inclinata disegnata come poligono (Clip + `Path`), senza Rotation (tagli su Windows/cambio monitor); colonna foto Auto, titolo usa tutto lo spazio; "Annulla" ~62%; testo bottone premio centrato (`LayoutPrizeButtons`, correzione 0,09 em); nuova pagina `PrizeCalculatorPage` ("Calcola vincite" dalla home): 5 premi, schemi Classica 5/10/15/25/45 e A dimezzamento 6,25/6,25/12,5/25/50, arrotondamento per difetto a 0,10 € con resto alla Karatombola. Niente Tombolino (decisione utente).
- [x] **F7.5d** Feedback 2026-12-01: dissolvenza ai bordi del titolo che scorre (`fade_left/right`, colore = punto di PageGradient, proiezione sulla diagonale in pixel); titolo a grandezza fissa 108·f (non più ingrandito per i titoli corti); scala UI corretta già alla prima apertura (aggancio a XamlRoot ritentato finché pronto + `SizeChanged` del contenuto; prima restava 1 finché non si cliccava un'altra finestra).
- [x] **F7.8** Pubblicazione Windows (2026-12-01): `Pubblicazione/Karatombola-win-x64` (~1,2 GB, self-contained, non serve installare .NET né Windows App SDK; esclusa da git). Comando: dal progetto `dotnet publish Karatombola.csproj -f net10.0-windows10.0.19041.0 -c Release -p:RuntimeIdentifierOverride=win-x64 -p:SelfContained=true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o ..\Pubblicazione\Karatombola-win-x64` (non usare `-r win-x64`: fallisce sul TFM Mac).
- [x] **F7.9** Pulizia risorse (2026-12-01): eliminati `Images/` down, up, next, pause, play, playlist, prev, prev_white (.png), `Fonts/FluentUI.cs`, `Fonts/OpenSans-Semibold.ttf` (+ registrazione in MauiProgram), `artists/mina.jpg` (Il cielo in una stanza ora è di Gino Paoli), file `.DS_Store`; eliminati anche `Plan/screenshots` e `Plan/stili` (i riferimenti a quei file più sopra sono storici). Tenuti: `cover_90.png` (card "'90 · Presto"), appicon/splash svg, OpenSans-Regular (font base di Styles.xaml). Build 0/0.
- [ ] **F7.6** L'utente controlla `Plan/revisione-foto.html` (158 immagini, tutte scaricate; i 6 segnalati in arancione sono corretti per titolo alternativo) e indica eventuali foto sbagliate da sostituire/rimuovere.
- [ ] **F7.7** Test manuale utente (PC + TV), poi commit su `revisione-2026` solo su richiesta.

#### API per le pagine (F7.1)
- Stili (Karatombola.xaml): Button `PillPrimary` / `PillSecondary` / `PillPrimarySmall` / `PillSecondarySmall`; Border `DarkPanel`; Label `DarkPanelText`. Vecchi stili Kara* invariati. `PageGradient` ora 135° giallo-rosa-viola.
- Colori: `AccentYellow` (#FFE14D), `DarkRowAlt` (#14FFFFFF).
- Risorse scalate (UiScale): `FontGiant`(96), `FontCountdown`(220), `OutlineWidth`(4), `ShadowOffset`(6), `PillBorder`(3), oltre a FontHero/Title/Large/Body/Small, IconSize, ButtonPadding, CardPadding.
- `xmlns:c="clr-namespace:Karatombola.Controls"`.
- `c:OutlinedLabel`: Text, FontSize, FontFamily(BriceBlack), TextColor(White), StrokeColor(Black), StrokeWidth, ShadowOffset, HorizontalTextAlignment, LineBreakMode(NoWrap), MaxLines(1), FillColor(#FFE14D), FillProgress(0..1); metodi `StartKaraoke(TimeSpan)`, `StopKaraoke()` (mantiene il progresso), `ResetKaraoke()`, `double MeasureTextWidth()` (solo testo, senza contorno/ombra; il controllo ha padding StrokeWidth a sx/alto e StrokeWidth+ShadowOffset a dx/basso).
- `c:Equalizer`: BarCount(4), BarColor(Black), BarWidth(10), IsPlaying; altezza barre relativa a HeightRequest.
- `SongUtil.GetArtistSlug(string)`; `static Task<ImageSource?> SongUtil.LoadArtistImageAsync(string artist)` (null se manca la foto; cache in memoria).

---

## 6. Scenari di test manuale
1. Aprire "Lista brani" di ogni categoria come **prima** azione dopo l'avvio → lista corretta, nessun crash.
2. Aprire lista '80 e poi lista Disney → la seconda mostra Disney.
3. Avviare partita, premere Esci durante il countdown → nessuna musica parte dopo.
4. Next ripetuto velocemente 10 volte → un solo brano suona, slider coerente.
5. Lasciare finire un brano → bottoni in stato coerente.
6. Estrarre "Il mio giorno più bello nel mondo" (categoria 2000) → suona.
7. Titolo lungo → scorre; titolo corto → fermo; ridimensionare la finestra durante la partita.
8. Vincita: Ambo → "Sì" → annulla → torna Ambo.
9. Arrivare a 90 estrazioni (debug: abbassare il limite) → messaggio unico, niente crash.
10. Tutte le pagine a tutte le risoluzioni §4, finestra ridimensionata a mano, F11.

---

## 7. Registro avanzamento
> **Stato al 2026-12-01:** stile "Originale acceso + karaoke" applicato e rivisto (F7.1–F7.5), build Windows 0 errori; 158 foto in `Resources/Raw/artists`. Nulla è committato (branch `revisione-2026`, include anche le modifiche non committate preesistenti dell'utente). Prossimi passi dell'utente: F7.6 (controllo foto) e F7.7 (test PC + TV).

| Data | Fase | Note |
|------|------|------|
| 2026-11-30 | Analisi | Analisi completata, piano scritto, decisioni raccolte. Nessuna modifica al codice. |
| 2026-11-30 | F0 + F1 | Retarget net10.0 (maccatalyst + windows), rimossi Android/iOS/Tizen, .DS_Store esclusi, file k_2000 rinominato NFC (+ check DEBUG file mancanti). Logica rifatta: `SongUtil.LoadAsync`, `PlayPage` (CTS, timer unico, PlaybackEnded, StopAndDisposePlayer, fine estrazioni, animazione titolo su larghezza pagina, annulla premio, contatore N/90), `SongListPage` async, `AppShell` solo MainPage. `MauiProgram` spostato nel namespace `Karatombola` (serviva a Platforms/Windows). Build Windows ok, 0 errori. Scenari §6 non provati a mano. |
| 2026-11-30 | F2 | `Utils/UiScale.cs` (+ hook in `App.CreateWindow`, tema Light), `Resources/Styles/Karatombola.xaml` (risorse + stili Kara*, merged in App.xaml), `Platforms/Windows/WindowsWindowSetup.cs` (massimizzata, min 1024x600, F11, Spazio/N/Freccia dx/Esc su PlayPage), Mac 1440x900 min 1024x600; `PlayPage` espone TogglePlayPause/Next/RequestExit. Build Windows 0 errori; GUI non provata. |
| 2026-11-30 | Fix verifica | Risolti P1-P6 di VERIFICA.md (P0 gia' risolto nel csproj): durata/slider PlayPage, titolo in ScrollView orizzontale, barra superiore opacita' 0.5, back Shell nascosto (NavBarIsVisible + NavigationView.IsBackButtonVisible in AppShell), celle StartPage quadrate e bottoni di pari altezza, ModalPage a 4 colonne, artista con ", ". Screenshot `*_v2` in Plan/screenshots. |
