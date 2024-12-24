using Plugin.Maui.Audio;

namespace Karatombola.Pages;

public partial class PlayPage : ContentPage
{
    public Dictionary<int, string> playedSongList = new Dictionary<int, string>();
    int actualDraw = 0;
    string kFileName = string.Empty, kTypeName = string.Empty;
    int counter = 1;
    Song song = null;
    public double Duration => player?.Duration ?? 1;
    private bool isUpdatingSlider = false;
    IAudioPlayer player;

    public PlayPage(string kType)
    {
        InitializeComponent();

        btn_start.IsVisible = true;

        switch (kType)
        {
            case "btn_k80":
                kFileName = "k_80.csv";
                kTypeName = "'80"; break;
            case "btn_k90":
                kFileName = "k_90.csv";
                kTypeName = "'90"; break;
            case "btn_k2000":
                kFileName = "k_2000.csv";
                kTypeName = "2000"; break;

            case "btn_kdisney":
                kFileName = "k_disney.csv";
                kTypeName = "Disney";
                btn_start.FontFamily = "Disney";
                lbl_counter.FontFamily = "Disney";
                lbl_type.FontFamily = "Disney";
                break;

        }
        lbl_type.Text = kTypeName;
        SongUtil.ReadSongList(kFileName);
    }

    private async void OnStartClick(object sender, EventArgs e)
    {
        btn_start.IsVisible = false;
        lbl_counter.IsVisible = true;

        string songPath = $"Raw/songs/countdown.mp3";
        var path = await FileSystem.Current.OpenAppPackageFileAsync(songPath);
        player = AudioManager.Current.CreatePlayer(path);
        player.Play();

        lbl_counter.Text = "3";
        await Task.Delay(1000);
        lbl_counter.Text = "2";
        await Task.Delay(1000);
        lbl_counter.Text = "1";
        await Task.Delay(1000);
        lbl_counter.IsVisible = false;

        lbl_title.IsVisible = lbl_artist.IsVisible = btn_win.IsVisible =
        lbl_songCurrentPosition.IsVisible = lbl_songDuration.IsVisible =
        song_slider.IsVisible = btn_prevList.IsVisible = btn_pause.IsVisible =
        btn_next.IsVisible = btn_karaoke.IsVisible = true;

        // 1à estrazione
        DrawSong();
    }

    private async void OnOpenModalClicked(object sender, EventArgs e)
    {
        await Navigation.PushModalAsync(new ModalPage(playedSongList));
    }

    private async void OnPauseClick(object sender, EventArgs e)
    {
        if (player.IsPlaying)
        {
            player.Pause();
            isUpdatingSlider = false;
            btn_pause.IsVisible = false;
            btn_play.IsVisible = true;
        }
    }

    private async void OnPlayClick(object sender, EventArgs e)
    {
        if (!player.IsPlaying)
        {
            player.Play();
            btn_pause.IsVisible = true;
            btn_play.IsVisible = false;
            await UpdateSliderAsync();
        }
    }

    private async void OnNextClick(object sender, EventArgs e)
    {
        try
        {
            btn_pause.IsVisible = true;
            btn_play.IsVisible = false;
            player.Stop();
            player.Dispose();
            DrawSong();
            isUpdatingSlider = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
    }

    private async void OnLinkClick(object sender, EventArgs e)
    {
        player.Pause();
        btn_pause.IsVisible = false;
        btn_play.IsVisible = true;
        await Launcher.OpenAsync(new Uri(song.YTLink));
    }

    private async void OnWinClick(object sender, EventArgs e)
    {
        string prizeType = "";
        WinType winType = 0;
        var button = (Button)sender;

        player.Volume = 0.3;

        switch (button.Text)
        {
            case "Ambo": prizeType = "Ambo"; winType = WinType.Ambo; break;
            case "Terno": prizeType = "Terno"; winType = WinType.Terno; break;
            case "Quaterna": prizeType = "Quaterna"; winType = WinType.Quaterna; break;
            case "Cinquina": prizeType = "Cinquina"; winType = WinType.Cinquina; break;
            case "Karatombola": prizeType = "Karatombola"; winType = WinType.Karatombola; break;
        }

        bool answer = false;

        if (button.Text.Equals("Karatombola"))
            answer = await DisplayAlert($"Qualcuno ha fatto {prizeType}?", "Premendo \"Si\" terminerai la partita!", "Si", "No");
        else
            answer = await DisplayAlert($"Qualcuno ha fatto {prizeType}?", "Se c'è stata una vincita premi Si", "Si", "No");

        if (answer)
        {
            switch (winType)
            {
                case WinType.Ambo:
                    btn_win.Text = "Terno";
                    player.Volume = 1;
                    break;
                case WinType.Terno:
                    btn_win.Text = "Quaterna";
                    player.Volume = 1;
                    break;
                case WinType.Quaterna:
                    btn_win.Text = "Cinquina";
                    player.Volume = 1;
                    break;
                case WinType.Cinquina:
                    btn_win.Text = "Karatombola";
                    player.Volume = 1;
                    break;
                case WinType.Karatombola:
                    player.Stop();
                    player.Dispose();
                    await Navigation.PopAsync();
                    break;
            }
        }
        else
            player.Volume = 1;
    }

    private async void OnBackClick(object sender, EventArgs e)
    {
        bool answer = await DisplayAlert("Uscire dalla partita?", "Se esci perderai i progressi!", "Si", "No");

        if (answer)
        {
            if (player == null)
            {
                await Navigation.PopAsync();
            }
            else
            {
                player.Stop();
                player.Dispose();
                await Navigation.PopAsync();
            }
        }
    }

    private async void OnDownClick(object sender, EventArgs e)
    {
        if (pnl_exit.IsVisible)
        {
            pnl_exit.IsVisible = false;
            btn_updown.Source = "down.png";
            lbl_karatombola.IsVisible = true;
            lbl_type.IsVisible = true;
        }
        else
        {
            pnl_exit.IsVisible = true;
            btn_updown.Source = "up.png";
            lbl_karatombola.IsVisible = false;
            lbl_type.IsVisible = false;
        }
    }

    private int DrawNumber()
    {
        Random rnd = new Random();
        int rndNumber;

        do
        {
            rndNumber = rnd.Next(1, 91);
        } while (playedSongList.ContainsKey(rndNumber));

        return rndNumber;
    }

    private async void DrawSong()
    {
        if (counter <= 90)
        {
            actualDraw = DrawNumber();
            song = SongUtil.songDictionary[actualDraw];
            lbl_title.Text = song.Title;
            lbl_artist.Text = song.Artist.Replace(",", ", ");
            playedSongList[actualDraw] = song.Title;
            counter++;

            // player
            try
            {
                string songPath = $"Raw/songs/{kFileName.Replace(".csv", "")}/{song.FileName}";
                var path = await FileSystem.Current.OpenAppPackageFileAsync(songPath);

                player = AudioManager.Current.CreatePlayer(path);

                song_slider.Value = player.CurrentPosition;
                song_slider.Maximum = Duration;
                lbl_songDuration.Text = SecondsToStringConverter.Convert(player.Duration).ToString();

                player.Play();
                await UpdateSliderAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }

            // Title animation
            var mainDisplayInfo = DeviceDisplay.MainDisplayInfo;
            double widthPixels = mainDisplayInfo.Width;

            double diff = (widthPixels - 200) - GetTextWidth(lbl_title);
            Animation animation = null;

            if (diff < 0)
            {
                await Task.Delay(500);
                animation = new Animation(v => lbl_title.TranslationX = v, 0, -GetTextWidth(lbl_title) / 2);
                animation.Commit(this, "TitleAnimation", 16, 10000, Easing.Linear, (v, c) => lbl_title.TranslationX = 0, () => true);
            }
            else
            {
                this.AbortAnimation("TitleAnimation");
            }
        }
        else
        {
            bool answer = await DisplayAlert("Estrazioni terminate!", "Sono state estratte tutte e 90 le canzoni, gioco finito.", "Daje", "Torna alla pagina principale");
            if (!answer)
            {
                player.Dispose();
                await Navigation.PopAsync();
            }
        }
    }

    private void OnSliderValueChanged(object sender, ValueChangedEventArgs e)
    {
        if (Math.Abs(e.NewValue - player.CurrentPosition) > 0.5)
        {
            player.Seek(e.NewValue);
            lbl_songCurrentPosition.Text = SecondsToStringConverter.Convert(e.NewValue).ToString();
        }
    }

    private async Task UpdateSliderAsync()
    {
        isUpdatingSlider = true;
        while (player.IsPlaying && isUpdatingSlider)
        {
            song_slider.Value = player.CurrentPosition;
            lbl_songCurrentPosition.Text = SecondsToStringConverter.Convert(player.CurrentPosition).ToString();

            if (player.CurrentPosition >= player.Duration)
            {
                isUpdatingSlider = false;
                break;
            }

            await Task.Delay(500); // Aggiorna ogni 500ms
        }
    }

    private double GetTextWidth(Label label)
    {
        var size = label.Measure(double.PositiveInfinity, double.PositiveInfinity);
        return size.Width;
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