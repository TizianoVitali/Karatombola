using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using Plugin.Maui.Audio;

namespace Karatombola.Pages;

public partial class PlayPage : ContentPage
{
    public Dictionary<int, string> playedSongList = new Dictionary<int, string>();

    private readonly string category;
    private readonly string kTypeName;
    private Dictionary<int, Song>? songs;
    private Song? song;

    private IAudioPlayer? player;
    private IDispatcherTimer? sliderTimer;
    private CancellationTokenSource? cts;
    private readonly Random rnd = new Random();

    private bool isUpdatingSlider;
    private bool isModalOpen;
    private bool playlistRequested;
    private bool endMessageShown;
    private bool exiting;
    private bool photoMode;
    private TaskCompletionSource<bool>? confirmTcs;

    // Premi assegnati, in ordine: l'ultimo si puo' annullare.
    // Ogni pagina e' una partita nuova: la lista parte vuota a ogni PlayPage.
    private readonly Stack<AwardedPrize> awardedPrizes = new Stack<AwardedPrize>();

    private readonly record struct AwardedPrize(WinType Type, int Draw, string? SongTitle);

    public PlayPage(string kType)
    {
        InitializeComponent();

        category = SongUtil.CategoryFromStyleId(kType);
        kTypeName = SongUtil.GetTypeName(category);

        if (category == "k_disney")
        {
            btn_start.FontFamily = "Disney";
            lbl_counter.FontFamily = "Disney";
            lbl_title.FontFamily = "Disney";
            lbl_artist.FontFamily = "Disney";
            lbl_type.FontFamily = "Disney";
            lbl_drawCounter.FontFamily = "Disney";
        }

        lbl_type.Text = kTypeName;
        btn_start.IsVisible = true;
        btn_start.IsEnabled = false; // abilitato a playlist caricata

        sliderTimer = Dispatcher.CreateTimer();
        sliderTimer.Interval = TimeSpan.FromMilliseconds(500);
        sliderTimer.Tick += OnSliderTimerTick;

        SizeChanged += (_, _) => OnLayoutChanged();
        pnl_titleArea.SizeChanged += (_, _) => OnLayoutChanged();
        pnl_playerHost.SizeChanged += (_, _) => LayoutPlayer();
        // Solo l'altezza della riga premi incide sullo spazio del palco (la larghezza cambia a ogni premio).
        double prizesH = -1;
        pnl_prizes.SizeChanged += (_, _) =>
        {
            if (Math.Abs(pnl_prizes.Height - prizesH) < 0.5)
                return;
            prizesH = pnl_prizes.Height;
            OnLayoutChanged();
        };

        RefreshPrizeButtons();
    }

    // Cambio di scala (resize, cambio monitor/DPI): ricalcola le misure fatte da codice.
    private void OnUiScaleChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(OnLayoutChanged);

    // Mini-player: ~50% della pagina, centrato sulla riga se c'e' spazio; altrimenti si restringe/sposta
    // per non sovrapporsi a premio + Annulla (colonna sinistra) e al microfono (colonna destra).
    private void LayoutPlayer()
    {
        double hw = pnl_playerHost.Width, row = grd_bottom.Width;
        if (hw <= 0 || row <= 0 || Width <= 0)
            return;
        double w = Math.Min(Math.Max(460 * Karatombola.Utils.UiScale.Factor, Width * 0.5), hw);
        pnl_player.WidthRequest = w;
        pnl_player.TranslationX = Math.Clamp((row - w) / 2 - pnl_playerHost.X, 0, hw - w);
    }

    private void OnLayoutChanged()
    {
        // Dimensioni oltre la scala delle risorse condivise (UiScale.Factor: 1 a 1920x1080).
        double f = Karatombola.Utils.UiScale.Factor;
        btn_start.FontSize = 100 * f;
        double titleSize = TitleFontSize(f);
        lbl_title.FontSize = titleSize;
        lbl_title.StrokeWidth = Math.Max(2, Math.Round(titleSize * 0.035));
        lbl_title.ShadowOffset = Math.Max(3, Math.Round(titleSize * 0.05));
        grd_text.ColumnSpacing = photoMode ? 0 : 24 * f;
        lbl_artist.FontSize = ArtistFontSize(f);
        btn_win.MinimumWidthRequest = 300 * f;
        LayoutPrizeButtons(f);
        btn_karaoke.WidthRequest = btn_karaoke.HeightRequest = 100 * f;
        btn_karaoke.CornerRadius = (int)(50 * f);

        foreach (var eq in new[] { eq_top, eq_left, eq_right })
        {
            eq.HeightRequest = 110 * f;
            eq.BarWidth = 12 * f;
        }

        double icon = 40 * f;
        foreach (var b in new[] { btn_prevList, btn_play, btn_pause, btn_next })
            b.WidthRequest = b.HeightRequest = icon;
        LayoutPlayer();

        // Foto (versione B): 470x517 a scala 1, in colonna Auto attaccata a destra; al massimo ~38% del
        // palco e limitata all'altezza disponibile, cosi' il titolo ha tutto il resto della larghezza.
        double pw = 470 * f;
        double colW = grd_stage.Width > 0 ? (grd_stage.Width - grd_stage.ColumnSpacing) * 0.38 : double.PositiveInfinity;
        double stageH = double.PositiveInfinity;
        if (grd_main.Height > 0)
        {
            stageH = grd_main.Height - grd_top.Height - grd_bottom.Height - grd_main.RowSpacing * 3
                     - (pnl_prizes.IsVisible ? pnl_prizes.Height : 0);
        }
        // L'ellisse ruotata di -12 gradi (+ anello) ingombra piu' del suo rettangolo: il contenitore esterno,
        // non ruotato, prende tutto l'ingombro, altrimenti WinUI taglia la foto con bordi dritti.
        // Niente TranslationX: lo spostamento a destra e' un margine sinistro dentro la colonna.
        double cos = Math.Cos(12 * Math.PI / 180), sin = Math.Sin(12 * Math.PI / 180);
        double BoxW(double w) { double a = w / 2 + 6, b = w * 1.1 / 2 + 6; return 2 * Math.Sqrt(a * a * cos * cos + b * b * sin * sin); }
        double BoxH(double w) { double a = w / 2 + 6, b = w * 1.1 / 2 + 6; return 2 * Math.Sqrt(a * a * sin * sin + b * b * cos * cos); }
        double shift = 60 * f;
        double maxW = double.IsInfinity(colW) ? double.PositiveInfinity : colW - 10;
        while (pw > 60 && (BoxW(pw) > maxW || BoxH(pw) > stageH - 10))
            pw -= 4;
        double ph = pw * 1.1;
        double bw = BoxW(pw), bh = BoxH(pw);
        grd_photo.WidthRequest = bw;
        grd_photo.HeightRequest = bh;
        grd_photo.TranslationX = 0;
        grd_photo.Margin = new Thickness(shift / 2, 0, 0, 0); // piccolo stacco dal titolo
        grd_stage.MinimumHeightRequest = photoMode ? bh : -1;
        img_artist.WidthRequest = bw;
        img_artist.HeightRequest = bh;
        img_artist.Clip = TiltedEllipse(bw / 2, bh / 2, pw / 2, ph / 2);
        ring_photo.Data = TiltedEllipse(bw / 2, bh / 2, pw / 2, ph / 2);

        foreach (var chip in lst_prizes.Children.OfType<Border>())
            chip.Padding = new Thickness(Math.Round(16 * f), Math.Round(5 * f));

        // I font dinamici possono essere aggiornati subito dopo: ricalcola a layout concluso.
        Dispatcher.Dispatch(UpdateTitleAnimation);
    }

    // Bottone premio + Annulla, scalati con UiScale.Factor.
    private void LayoutPrizeButtons(double f)
    {
        // Premio: stesso ingombro del padding condiviso (28,14 a scala 1), ma con il testo centrato
        // otticamente: il padding verticale viene spostato dall'alto verso il basso (o viceversa)
        // secondo le metriche del font, lasciando invariata l'altezza totale della pillola.
        double fs = Math.Round(48 * f);
        double h = Math.Round(28 * f), v = Math.Round(14 * f);
        double shift = Math.Clamp(Math.Round(fs * OpticalShiftEm(btn_win.FontFamily)), -v, v);
        btn_win.FontSize = fs;
        btn_win.Padding = new Thickness(h, v - shift, h, v + shift);

        // Annulla: ~62% della pillola piccola (FontBody 30, padding 28,14, bordo 3 a scala 1).
        btn_undo.FontSize = Math.Max(12, Math.Round(19 * f));
        btn_undo.Padding = new Thickness(Math.Max(8, Math.Round(17 * f)), Math.Max(4, Math.Round(9 * f)));
        btn_undo.BorderWidth = 2;
    }

    // Spostamento (in em, positivo = verso l'alto) che porta il centro visivo dei glifi al centro della
    // riga di testo. Su Windows (DirectWrite) la riga e' alta winAscent+winDescent:
    //  - Brice Black: riga 1135+283, baseline a 1135, maiuscole 700 / minuscole 500 -> testo ~0.09 em troppo in basso;
    //  - Waltograph (Disney): riga 800+291, glifi alti ~710 -> testo ~0.09 em troppo in alto.
    // Su Mac le metriche usate sono diverse (hhea): nessuna correzione.
    private static double OpticalShiftEm(string? fontFamily)
    {
#if WINDOWS
        return fontFamily switch
        {
            "BriceBlack" => 0.09,
            "Disney" => -0.09,
            _ => 0
        };
#else
        return 0;
#endif
    }

    // Ellisse (semiassi rx, ry) inclinata di -12 gradi attorno a (cx, cy), come poligono chiuso.
    private static PathGeometry TiltedEllipse(double cx, double cy, double rx, double ry)
    {
        double t = -12 * Math.PI / 180, ct = Math.Cos(t), st = Math.Sin(t);
        Point P(double a) { double x = rx * Math.Cos(a), y = ry * Math.Sin(a); return new Point(cx + x * ct - y * st, cy + x * st + y * ct); }
        var fig = new PathFigure { StartPoint = P(0), IsClosed = true, IsFilled = true };
        var poly = new PolyLineSegment();
        for (int i = 1; i < 120; i++)
            poly.Points.Add(P(2 * Math.PI * i / 120));
        fig.Segments.Add(poly);
        var g = new PathGeometry();
        g.Figures.Add(fig);
        return g;
    }

    // Artista: 60*f; se non entra su una riga rimpicciolisce fino al 60%, poi va a capo.
    private double ArtistFontSize(double f)
    {
        double baseSize = 60 * f;
        double avail = grd_text.Width;
        double cur = lbl_artist.FontSize;
        if (avail <= 0 || cur <= 0 || string.IsNullOrEmpty(lbl_artist.Text))
            return baseSize;
        double w = lbl_artist.Measure(double.PositiveInfinity, double.PositiveInfinity).Width * baseSize / cur;
        return w <= avail ? baseSize : Math.Max(baseSize * 0.6, baseSize * avail / w);
    }

    // Titolo: grandezza fissa (108 a scala 1, segue solo la scala dello schermo), uguale per tutte le canzoni;
    // i titoli lunghi scorrono. Richiesta utente: non ingrandire/rimpicciolire in base alla lunghezza.
    private static double TitleFontSize(double f) => 108 * f;

    // Versione A (centrata, equalizzatori ai lati) o B (colonna sinistra + foto a destra).
    private void ApplyLayout(ImageSource? photo)
    {
        photoMode = photo != null;
        img_artist.Source = photo;
        grd_photo.IsVisible = photoMode;
        // Colonna foto Auto (grande quanto la foto, attaccata a destra): il titolo usa tutto il resto.
        grd_stage.ColumnDefinitions[0].Width = GridLength.Star;
        grd_stage.ColumnDefinitions[1].Width = photoMode ? GridLength.Auto : new GridLength(0);

        eq_top.IsVisible = photoMode;
        eq_left.IsVisible = eq_right.IsVisible = !photoMode;
        lbl_artist.HorizontalTextAlignment = photoMode ? TextAlignment.Start : TextAlignment.Center;
        lbl_title.HorizontalTextAlignment = photoMode ? TextAlignment.Start : TextAlignment.Center;
    }

    // ---------------------------------------------------------------- ciclo di vita

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        Karatombola.Utils.UiScale.Changed -= OnUiScaleChanged;
        Karatombola.Utils.UiScale.Changed += OnUiScaleChanged;

        if (isModalOpen || playlistRequested)
            return;
        playlistRequested = true;

        try
        {
            songs = await SongUtil.LoadAsync(category);
            btn_start.IsEnabled = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            await DisplayAlertAsync("Errore", ex.Message, "OK");
            await ExitAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        // Aprire la cronologia (pagina modale) non deve fermare la musica.
        if (isModalOpen)
            return;

        CancelAndCleanup();
    }

    private void CancelAndCleanup()
    {
        Karatombola.Utils.UiScale.Changed -= OnUiScaleChanged;

        cts?.Cancel();
        cts?.Dispose();
        cts = null;

        sliderTimer?.Stop();
        this.AbortAnimation("TitleAnimation");
        StopAndDisposePlayer();
    }

    private async Task ExitAsync()
    {
        if (exiting)
            return;
        exiting = true;

        CancelAndCleanup();
        await Navigation.PopAsync();
    }

    // ---------------------------------------------------------------- audio

    private void StopAndDisposePlayer()
    {
        sliderTimer?.Stop();

        var p = player;
        player = null;
        if (p == null)
            return;

        p.PlaybackEnded -= OnPlaybackEnded;
        try
        {
            p.Stop();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
        p.Dispose();
    }

    private void SetPlayingState(bool playing)
    {
        btn_pause.IsVisible = playing;
        btn_play.IsVisible = !playing;
        eq_top.IsPlaying = eq_left.IsPlaying = eq_right.IsPlaying = playing;
    }

    private void OnPlaybackEnded(object? sender, EventArgs e)
    {
        Dispatcher.Dispatch(async () =>
        {
            // Evento di un player ormai sostituito/rilasciato: ignora.
            if (!ReferenceEquals(sender, player))
                return;

            sliderTimer?.Stop();
            SetPlayingState(false);
            SetSliderPosition(player?.Duration ?? 0);

            if (songs != null && playedSongList.Count >= SongUtil.SongCount)
                await ShowEndOfDrawsAsync();
        });
    }

    private void OnSliderTimerTick(object? sender, EventArgs e)
    {
        var p = player;
        if (p == null)
            return;

        UpdateDuration(p);
        SetSliderPosition(p.CurrentPosition);
    }

    // La durata puo' risultare 0 finche' il player non ha caricato il brano: la rilegge quando disponibile.
    private void UpdateDuration(IAudioPlayer p)
    {
        double d = p.Duration;
        if (d > 0 && Math.Abs(song_slider.Maximum - d) > 0.01)
        {
            song_slider.Minimum = 0;
            song_slider.Maximum = d;
            lbl_songDuration.Text = SecondsToStringConverter.Convert(d).ToString();
        }
    }

    private void SetSliderPosition(double seconds)
    {
        isUpdatingSlider = true;
        try
        {
            song_slider.Value = Math.Min(seconds, song_slider.Maximum);
            lbl_songCurrentPosition.Text = SecondsToStringConverter.Convert(seconds).ToString();
        }
        finally
        {
            isUpdatingSlider = false;
        }
    }

    private void OnSliderValueChanged(object sender, ValueChangedEventArgs e)
    {
        var p = player;
        if (isUpdatingSlider || p == null)
            return;

        if (Math.Abs(e.NewValue - p.CurrentPosition) > 0.5)
        {
            p.Seek(e.NewValue);
            lbl_songCurrentPosition.Text = SecondsToStringConverter.Convert(e.NewValue).ToString();
        }
    }

    // ---------------------------------------------------------------- avvio e countdown

    private async void OnStartClick(object sender, EventArgs e)
    {
        if (songs == null)
            return;

        btn_start.IsVisible = false;
        lbl_counter.IsVisible = true;

        var token = NewToken();

        try
        {
            await RunCountdownAsync(token);

            lbl_counter.IsVisible = false;
            grd_stage.IsVisible = grd_bottom.IsVisible = pnl_prizes.IsVisible = bdg_counter.IsVisible = true;

            // 1a estrazione
            await DrawSongAsync(token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private CancellationToken NewToken()
    {
        cts?.Cancel();
        cts?.Dispose();
        cts = new CancellationTokenSource();
        return cts.Token;
    }

    private async Task RunCountdownAsync(CancellationToken token)
    {
        IAudioPlayer? countdownPlayer = null;
        try
        {
            Stream stream = await FileSystem.Current.OpenAppPackageFileAsync("Raw/songs/countdown.mp3");
            if (token.IsCancellationRequested) { stream.Dispose(); token.ThrowIfCancellationRequested(); }

            countdownPlayer = AudioManager.Current.CreatePlayer(stream);
            countdownPlayer.Play();

            foreach (string n in new[] { "3", "2", "1" })
            {
                lbl_counter.Text = n;
                await Task.Delay(1000, token);
            }
        }
        finally
        {
            if (countdownPlayer != null)
            {
                try { countdownPlayer.Stop(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                countdownPlayer.Dispose();
            }
        }
    }

    // ---------------------------------------------------------------- comandi

    private async void OnOpenModalClicked(object sender, EventArgs e)
    {
        isModalOpen = true;
        try
        {
            var modal = new ModalPage(playedSongList, songs);
            modal.Disappearing += (_, _) => isModalOpen = false;
            await Navigation.PushModalAsync(modal);
        }
        catch (Exception ex)
        {
            isModalOpen = false;
            Debug.WriteLine(ex.Message);
        }
    }


    // --- Scorciatoie da tastiera (chiamate dall'handler globale Windows) ---
    internal bool IsModalOpen => isModalOpen;

    internal void TogglePlayPause()
    {
        if (isModalOpen || ovl_confirm.IsVisible || player == null)
            return;
        if (btn_pause.IsVisible)
            OnPauseClick(this, EventArgs.Empty);
        else
            OnPlayClick(this, EventArgs.Empty);
    }

    internal void Next()
    {
        if (isModalOpen || ovl_confirm.IsVisible || !grd_bottom.IsVisible || !btn_next.IsEnabled)
            return;
        OnNextClick(this, EventArgs.Empty);
    }

    internal void RequestExit()
    {
        if (isModalOpen)
            return;
        // Esc con l'overlay di conferma aperto equivale a "No".
        if (ovl_confirm.IsVisible)
        {
            CloseConfirm(false);
            return;
        }
        OnBackClick(this, EventArgs.Empty);
    }

    private void OnPauseClick(object sender, EventArgs e)
    {
        var p = player;
        if (p == null)
            return;

        if (p.IsPlaying)
            p.Pause();
        sliderTimer?.Stop();
        SetPlayingState(false);
    }

    private void OnPlayClick(object sender, EventArgs e)
    {
        var p = player;
        if (p == null)
            return;

        // Brano finito: riparte dall'inizio.
        if (p.Duration > 0 && p.CurrentPosition >= p.Duration - 0.2)
            p.Seek(0);

        p.Play();
        SetPlayingState(true);
        sliderTimer?.Start();
    }

    private async void OnNextClick(object sender, EventArgs e)
    {
        try
        {
            var token = NewToken();
            await DrawSongAsync(token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async void OnLinkClick(object sender, EventArgs e)
    {
        if (song == null)
            return;

        if (player != null)
        {
            player.Pause();
            sliderTimer?.Stop();
            SetPlayingState(false);
        }

        try
        {
            await Launcher.OpenAsync(new Uri(song.YTLink));
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    private async void OnBackClick(object sender, EventArgs e)
    {
        if (ovl_confirm.IsVisible)
            return;
        bool answer = await ConfirmAsync("Uscire dalla partita?", null, "Se esci perderai i progressi!", "Sì", "No");

        if (answer)
            await ExitAsync();
    }

    // ---------------------------------------------------------------- vincite

    private WinType CurrentPrize => (WinType)(awardedPrizes.Count + 1);

    private void RefreshPrizeButtons()
    {
        btn_win.Text = CurrentPrize.ToString();
        btn_undo.IsVisible = awardedPrizes.Count > 0;
        lbl_prizesEmpty.IsVisible = awardedPrizes.Count == 0;
    }

    // Pillola nera compatta "AMBO  12/90" (tooltip: brano in corso al momento della vincita).
    private View CreatePrizeChip(AwardedPrize prize)
    {
        double f = Karatombola.Utils.UiScale.Factor;
        var yellow = Application.Current?.Resources.TryGetValue("AccentYellow", out var c) == true && c is Color col
            ? col : Color.FromArgb("#FFE14D");

        var name = new Label
        {
            Text = prize.Type.ToString().ToUpperInvariant(),
            FontFamily = "BriceBlack",
            TextColor = yellow,
            VerticalOptions = LayoutOptions.Center
        };
        name.SetDynamicResource(Label.FontSizeProperty, "FontSmall");

        var draw = new Label
        {
            Text = $"{prize.Draw}/{SongUtil.SongCount}",
            FontFamily = "DoyleRegular",
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        draw.SetDynamicResource(Label.FontSizeProperty, "FontSmall");

        var chip = new Border
        {
            BackgroundColor = Colors.Black,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 100 },
            Padding = new Thickness(Math.Round(16 * f), Math.Round(5 * f)),
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = false,
            Content = new HorizontalStackLayout { Spacing = 8, Children = { name, draw } }
        };
        if (!string.IsNullOrEmpty(prize.SongTitle))
            ToolTipProperties.SetText(chip, $"Estrazione {prize.Draw}: {prize.SongTitle}");
        return chip;
    }

    private async void OnWinClick(object sender, EventArgs e)
    {
        if (ovl_confirm.IsVisible)
            return;

        WinType winType = CurrentPrize;
        string prizeType = winType.ToString();

        var p = player;
        if (p != null)
            p.Volume = 0.3;

        string? sub = winType == WinType.Karatombola ? "Premendo Sì terminerai la partita" : null;
        bool answer = await ConfirmAsync("Qualcuno ha fatto", prizeType.ToUpperInvariant() + "?", sub, "Sì!", "No");

        // Il player potrebbe essere cambiato mentre l'alert era aperto.
        if (player != null)
            player.Volume = 1;

        if (!answer)
            return;

        if (winType == WinType.Karatombola)
        {
            await ExitAsync();
            return;
        }

        var prize = new AwardedPrize(winType, playedSongList.Count, song?.Title);
        awardedPrizes.Push(prize);
        lst_prizes.Children.Add(CreatePrizeChip(prize));
        RefreshPrizeButtons();
    }

    private void OnUndoWinClick(object sender, EventArgs e)
    {
        if (awardedPrizes.Count == 0)
            return;

        awardedPrizes.Pop();
        if (lst_prizes.Children.Count > 0)
            lst_prizes.Children.RemoveAt(lst_prizes.Children.Count - 1);
        RefreshPrizeButtons();
    }

    // ---------------------------------------------------------------- overlay di conferma

    private Task<bool> ConfirmAsync(string title, string? pill, string? sub, string yes, string no)
    {
        confirmTcs?.TrySetResult(false);
        confirmTcs = new TaskCompletionSource<bool>();

        double f = Karatombola.Utils.UiScale.Factor;
        ovl_title.FontSize = 70 * f;
        ovl_pillText.FontSize = 96 * f;
        ovl_title.Text = title;
        ovl_pillText.Text = pill;
        ovl_pill.IsVisible = !string.IsNullOrEmpty(pill);
        ovl_sub.Text = sub;
        ovl_sub.IsVisible = !string.IsNullOrEmpty(sub);
        ovl_yes.Text = yes;
        ovl_no.Text = no;
        ovl_confirm.IsVisible = true;
        return confirmTcs.Task;
    }

    private void CloseConfirm(bool result)
    {
        ovl_confirm.IsVisible = false;
        confirmTcs?.TrySetResult(result);
    }

    private void OnConfirmYes(object? sender, EventArgs e) => CloseConfirm(true);

    private void OnConfirmNo(object? sender, EventArgs e) => CloseConfirm(false);

    // ---------------------------------------------------------------- estrazione

    private int DrawNumber()
    {
        int rndNumber;

        do
        {
            rndNumber = rnd.Next(1, SongUtil.SongCount + 1);
        } while (playedSongList.ContainsKey(rndNumber));

        return rndNumber;
    }

    private async Task DrawSongAsync(CancellationToken token)
    {
        if (songs == null)
            return;

        if (playedSongList.Count >= SongUtil.SongCount)
        {
            btn_next.IsEnabled = false;
            await ShowEndOfDrawsAsync();
            return;
        }

        // Ferma il brano precedente prima di estrarre il prossimo.
        StopAndDisposePlayer();

        int actualDraw = DrawNumber();
        song = songs[actualDraw];
        lbl_title.Text = song.Title;
        lbl_artist.Text = song.Artist.Replace(",", ", ");
        playedSongList[actualDraw] = song.Title;
        lbl_drawCounter.Text = $"{playedSongList.Count}/{SongUtil.SongCount}";
        btn_next.IsEnabled = playedSongList.Count < SongUtil.SongCount;

        SetSliderPosition(0);

        lbl_title.ResetKaraoke();
        ImageSource? photo = null;
        try
        {
            photo = await SongUtil.LoadArtistImageAsync(song.Artist);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
        token.ThrowIfCancellationRequested();
        ApplyLayout(photo);
        OnLayoutChanged();
        UpdateTitleAnimation();

        try
        {
            Stream stream = await FileSystem.Current.OpenAppPackageFileAsync($"Raw/songs/{category}/{song.FileName}");
            if (token.IsCancellationRequested) { stream.Dispose(); token.ThrowIfCancellationRequested(); }

            var newPlayer = AudioManager.Current.CreatePlayer(stream);
            newPlayer.PlaybackEnded += OnPlaybackEnded;
            player = newPlayer;

            song_slider.Minimum = 0;
            song_slider.Maximum = Math.Max(newPlayer.Duration, 1);
            SetSliderPosition(0);
            lbl_songDuration.Text = SecondsToStringConverter.Convert(newPlayer.Duration).ToString();

            newPlayer.Play();
            double dur = newPlayer.Duration;
            lbl_title.StartKaraoke(TimeSpan.FromSeconds(dur > 0 ? Math.Min(5, dur) : 5));
            UpdateDuration(newPlayer);
            SetPlayingState(true);
            sliderTimer?.Start();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Impossibile riprodurre {song.FileName}: {ex.Message}");
            SetPlayingState(false);

            if (playedSongList.Count >= SongUtil.SongCount)
                await ShowEndOfDrawsAsync();
        }
    }

    private async Task ShowEndOfDrawsAsync()
    {
        if (endMessageShown)
            return;
        endMessageShown = true;
        btn_next.IsEnabled = false;

        bool answer = await DisplayAlertAsync("Estrazioni terminate!", "Sono state estratte tutte e 90 le canzoni, gioco finito.", "Daje", "Torna alla pagina principale");
        if (!answer)
            await ExitAsync();
    }

    // ---------------------------------------------------------------- animazione titolo

    /// <summary>
    /// Se il titolo e' piu' largo dello spazio disponibile (larghezza reale della pagina in DIP,
    /// meno il padding) lo fa scorrere avanti e indietro; altrimenti lo lascia fermo.
    /// Richiamato a ogni estrazione e a ogni ridimensionamento della finestra.
    /// </summary>
    private void UpdateTitleAnimation()
    {
        this.AbortAnimation("TitleAnimation");
        lbl_title.TranslationX = 0;
        fade_left.IsVisible = fade_right.IsVisible = false;

        double available = pnl_titleArea.Width;
        if (song == null || !grd_stage.IsVisible || available <= 0)
            return;

        double textWidth = lbl_title.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
        double overflow = textWidth - available;

        if (overflow <= 0)
        {
            // Entra nella colonna: centrato (versione A) o a sinistra (versione B).
            lbl_title.TranslationX = photoMode ? 0 : (available - textWidth) / 2;
            return;
        }

        // Il label deve avere la larghezza del testo (il contenitore clippa), altrimenti viene troncato.
        overflow += 4;

        // ~80 DIP/s nei tratti di scorrimento, che occupano il 40% del ciclo ciascuno.
        uint duration = (uint)Math.Max(6000, overflow * 31);

        SetupTitleFades(available);
        // Rampa breve: la sfumatura deve essere piena appena il testo comincia a uscire dal bordo.
        const double ramp = 6;
        void Move(double v)
        {
            lbl_title.TranslationX = v;
            // Sfuma solo il lato in cui c'e' testo nascosto: a riposo l'inizio del titolo resta pieno.
            fade_left.Opacity = Math.Clamp(-v / ramp, 0, 1);
            fade_right.Opacity = Math.Clamp((overflow + v) / ramp, 0, 1);
        }
        Move(0);

        var animation = new Animation();
        animation.Add(0.1, 0.5, new Animation(Move, 0, -overflow));
        animation.Add(0.6, 1.0, new Animation(Move, -overflow, 0));
        animation.Commit(this, "TitleAnimation", 16, duration, Easing.Linear, null, () => true);
    }

    private void SetupTitleFades(double available)
    {
        double f = Karatombola.Utils.UiScale.Factor;
        double w = Math.Min(90 * f, available / 5);
        fade_left.WidthRequest = fade_right.WidthRequest = w;

        // Posizione del titolo nella pagina (lo sfondo copre tutta la pagina).
        double x = 0, y = 0;
        for (Element? e = pnl_titleArea; e is VisualElement ve && e != this; e = e.Parent)
        {
            x += ve.X + ve.TranslationX;
            y += ve.Y;
        }
        y += pnl_titleArea.Height / 2;
        Color left = PageGradientAt(x, y), right = PageGradientAt(x + available, y);

        fade_left.Background = new LinearGradientBrush(
            [new GradientStop(left, 0), new GradientStop(left.WithAlpha(0), 1)], new Point(0, 0), new Point(1, 0));
        fade_right.Background = new LinearGradientBrush(
            [new GradientStop(right.WithAlpha(0), 0), new GradientStop(right, 1)], new Point(0, 0), new Point(1, 0));
        fade_left.IsVisible = fade_right.IsVisible = true;
    }

    // Colore di PageGradient (Karatombola.xaml: 0,0 -> 1,1; #FFE14D 0 · #FF8FD8 0.6 · #C77DFF 1) nel punto (x, y).
    private Color PageGradientAt(double x, double y)
    {
        // Le linee di uguale colore sono perpendicolari alla diagonale in pixel reali (non in coordinate
        // relative): t = proiezione del punto sulla diagonale (0,0)-(W,H).
        double W = Width, H = Height;
        double t = W > 0 && H > 0 ? Math.Clamp((x * W + y * H) / (W * W + H * H), 0, 1) : 0.5;
        Color a = Color.FromArgb("#FFE14D"), b = Color.FromArgb("#FF8FD8"), c = Color.FromArgb("#C77DFF");
        static Color Lerp(Color p, Color q, double k) =>
            new((float)(p.Red + (q.Red - p.Red) * k), (float)(p.Green + (q.Green - p.Green) * k), (float)(p.Blue + (q.Blue - p.Blue) * k));
        return t < 0.6 ? Lerp(a, b, t / 0.6) : Lerp(b, c, (t - 0.6) / 0.4);
    }

    enum WinType
    {
        Ambo = 1,
        Terno = 2,
        Quaterna = 3,
        Cinquina = 4,
        Karatombola = 5
    }
}
