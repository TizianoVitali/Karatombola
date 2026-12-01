using CsvHelper.Configuration.Attributes;

public class Song
{
    [Name("Title")]
    public string Title { get; set; } = string.Empty;

    [Name("Artist")]
    public string Artist { get; set; } = string.Empty;

    [Name("FileName")]
    public string FileName { get; set; } = string.Empty;

    public string YTLink => "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(Title + " karaoke");
}
