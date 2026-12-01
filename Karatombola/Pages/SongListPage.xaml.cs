namespace Karatombola.Pages;

public partial class SongListPage : ContentPage
{
    private readonly string category;
    private bool loaded;

    public SongListPage(string kType)
    {
        InitializeComponent();

        category = SongUtil.CategoryFromStyleId(kType);
        lbl_type.Text = SongUtil.GetTypeName(category);
        if (category == "k_disney")
            lbl_type.FontFamily = "Disney";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (loaded)
            return;
        loaded = true;

        try
        {
            var songs = await SongUtil.LoadAsync(category);
            FillTable(songs);
        }
        catch (Exception ex)
        {
            loaded = false;
            await DisplayAlertAsync("Errore", ex.Message, "OK");
        }
    }

    private async void OnBackClick(object sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void FillTable(Dictionary<int, Song> songDictionary)
    {
        SongsCollectionView.ItemsSource = songDictionary
            .OrderBy(kv => kv.Key)
            .Select((kv, i) => new SongListItem(kv.Key, kv.Value.Title, kv.Value.Artist, i % 2 == 1))
            .ToList();
    }
}

public record SongListItem(int Number, string Title, string Artist, bool IsAlt)
{
    public Color RowColor => IsAlt ? Color.FromArgb("#14FFFFFF") : Colors.Transparent;
    public string ArtistDisplay => Artist.Replace(", ", ",").Replace(",", ", ");
}
