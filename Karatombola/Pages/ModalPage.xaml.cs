namespace Karatombola.Pages
{
    public partial class ModalPage : ContentPage
    {
        public ModalPage(Dictionary<int, string> playedSongList, Dictionary<int, Song>? songs = null)
        {
            InitializeComponent();

            // L'ordine di inserimento corrisponde all'ordine di estrazione: il piu' recente va per primo.
            var songList = playedSongList.Reverse().Select((ps, index) => new PlayedSong
            {
                Id = ps.Key,
                Title = ps.Value,
                Artist = songs != null && songs.TryGetValue(ps.Key, out var song) ? song.Artist : string.Empty,
                IsLatest = index == 0,
                IsAlt = index % 2 == 1
            }).ToList();

            PlayedSongsCollectionView.ItemsSource = songList;
        }

        private async void OnCloseModalClicked(object sender, EventArgs e)
        {
            await Navigation.PopModalAsync();
        }
    }

    public class PlayedSong
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string ArtistDisplay => Artist.Replace(", ", ",").Replace(",", ", ");
        public bool IsLatest { get; set; }
        public bool IsAlt { get; set; }
        public Color RowColor => IsLatest ? Color.FromArgb("#FFE14D") : IsAlt ? Color.FromArgb("#14FFFFFF") : Colors.Transparent;
        public Color TextColor => IsLatest ? Colors.Black : Colors.White;
        public bool HasArtist => !string.IsNullOrWhiteSpace(Artist);
    }
}
