using System.Diagnostics;
using System.Globalization;
using CsvHelper;

namespace Karatombola
{
    public static class SongUtil
    {
        public const int SongCount = 90;

        /// <summary>
        /// Converte lo StyleId di un bottone di StartPage (btn_k80, btn_listk2000, ...) nella chiave categoria (k_80, k_2000, ...).
        /// Se il valore e' gia' una chiave categoria viene restituito invariato.
        /// </summary>
        public static string CategoryFromStyleId(string? styleId)
        {
            string id = styleId ?? string.Empty;
            if (id.StartsWith("btn_list", StringComparison.Ordinal))
                id = id.Substring("btn_list".Length);
            else if (id.StartsWith("btn_", StringComparison.Ordinal))
                id = id.Substring("btn_".Length);
            else
                return id;

            return id.StartsWith('k') ? "k_" + id.Substring(1) : id;
        }

        /// <summary>Nome visualizzato della categoria.</summary>
        public static string GetTypeName(string category) => category switch
        {
            "k_80" => "'80",
            "k_90" => "'90",
            "k_2000" => "2000",
            "k_disney" => "Disney",
            _ => string.Empty
        };

        private static readonly Dictionary<string, byte[]?> ArtistImageCache = new();

        /// <summary>Slug del primo artista: senza accenti, minuscolo, [^a-z0-9]+ -> "_", senza "_" ai bordi.</summary>
        public static string GetArtistSlug(string artist)
        {
            string first = (artist ?? string.Empty).Split(',')[0].Trim();
            var sb = new System.Text.StringBuilder();
            foreach (char c in first.Normalize(System.Text.NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            string s = System.Text.RegularExpressions.Regex.Replace(sb.ToString().ToLowerInvariant(), "[^a-z0-9]+", "_");
            return s.Trim('_');
        }

        /// <summary>Foto dell'artista (Raw/artists/{slug}.jpg) o null se non esiste.</summary>
        public static async Task<ImageSource?> LoadArtistImageAsync(string artist)
        {
            string slug = GetArtistSlug(artist);
            if (slug.Length == 0)
                return null;

            if (!ArtistImageCache.TryGetValue(slug, out byte[]? bytes))
            {
                try
                {
                    using Stream s = await FileSystem.Current.OpenAppPackageFileAsync($"Raw/artists/{slug}.jpg");
                    using var ms = new MemoryStream();
                    await s.CopyToAsync(ms);
                    bytes = ms.ToArray();
                }
                catch (Exception)
                {
                    bytes = null;
                }
                ArtistImageCache[slug] = bytes;
            }

            if (bytes == null)
                return null;
            byte[] data = bytes;
            return ImageSource.FromStream(() => new MemoryStream(data));
        }

        /// <summary>Carica la playlist della categoria (la riga N del CSV e' il numero N della tombola).</summary>
        public static async Task<Dictionary<int, Song>> LoadAsync(string category)
        {
            List<Song> songList;

            try
            {
                using Stream fileStream = await FileSystem.Current.OpenAppPackageFileAsync($"Raw/csv/{category}.csv");
                using var reader = new StreamReader(fileStream);
                using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
                songList = csv.GetRecords<Song>().ToList();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Impossibile leggere la playlist '{category}': {ex.Message}", ex);
            }

            if (songList.Count != SongCount)
                throw new InvalidOperationException($"La playlist '{category}' contiene {songList.Count} brani invece di {SongCount}.");

            var songs = new Dictionary<int, Song>(SongCount);
            for (int i = 0; i < songList.Count; i++)
                songs[i + 1] = songList[i];

#if DEBUG
            await CheckFilesAsync(category, songs);
#endif
            return songs;
        }

#if DEBUG
        private static async Task CheckFilesAsync(string category, Dictionary<int, Song> songs)
        {
            foreach (var (number, song) in songs)
            {
                try
                {
                    using Stream s = await FileSystem.Current.OpenAppPackageFileAsync($"Raw/songs/{category}/{song.FileName}");
                }
                catch (Exception)
                {
                    Debug.WriteLine($"[SongUtil] File mancante per {category} #{number} \"{song.Title}\": {song.FileName}");
                }
            }
        }
#endif
    }
}
