using System.Globalization;

namespace Karatombola.Pages;

/// <summary>
/// Divide un montepremi tra i premi della tombola secondo due schemi a percentuale.
/// Ogni premio e' arrotondato per difetto ai 10 centesimi; il resto va alla Karatombola,
/// cosi' la somma coincide sempre con il montepremi.
/// </summary>
public partial class PrizeCalculatorPage : ContentPage
{
    private const double StackWidth = 1100;
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    private static readonly string[] PrizeNames = { "Ambo", "Terno", "Quaterna", "Cinquina", "Karatombola" };
    private const int KaratombolaIndex = 4;

    // Percentuali nello stesso ordine di PrizeNames (somma 100).
    private static readonly decimal[] Classic = { 5m, 10m, 15m, 25m, 45m };
    private static readonly decimal[] Halving = { 6.25m, 6.25m, 12.5m, 25m, 50m };

    private readonly Label[] pctLabels = new Label[PrizeNames.Length];
    private readonly Label[] amountLabels = new Label[PrizeNames.Length];
    private Label lbl_total = null!;

    private bool halving;
    private bool? stacked;

    public PrizeCalculatorPage()
    {
        InitializeComponent();
        BuildRows();
        SizeChanged += OnPageSizeChanged;
        ApplyScheme();
    }

    // ---------------------------------------------------------------- layout

    private void OnPageSizeChanged(object? sender, EventArgs e)
    {
        if (Width <= 0) return;
        bool s = Width < StackWidth;
        if (stacked == s) return;
        stacked = s;

        content_grid.ColumnDefinitions.Clear();
        content_grid.RowDefinitions.Clear();
        content_grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        content_grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        if (s)
        {
            content_grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(pnl_table, 1); Grid.SetColumn(pnl_table, 0);
        }
        else
        {
            content_grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetRow(pnl_table, 0); Grid.SetColumn(pnl_table, 1);
        }
        Grid.SetRow(pnl_settings, 0); Grid.SetColumn(pnl_settings, 0);
    }

    private void BuildRows()
    {
        var yellow = Application.Current?.Resources.TryGetValue("AccentYellow", out var c) == true && c is Color col
            ? col : Color.FromArgb("#FFE14D");

        Label Make(string text, string family, Color color, string sizeKey, TextAlignment align = TextAlignment.Start)
        {
            var l = new Label
            {
                Text = text,
                FontFamily = family,
                TextColor = color,
                HorizontalTextAlignment = align,
                VerticalOptions = LayoutOptions.Center
            };
            l.SetDynamicResource(Label.FontSizeProperty, sizeKey);
            return l;
        }

        var dim = Color.FromArgb("#99FFFFFF");
        int row = 0;

        grd_prizes.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grd_prizes.Add(Make("Premio", "BriceBlack", dim, "FontSmall"), 0, row);
        grd_prizes.Add(Make("Quota", "BriceBlack", dim, "FontSmall", TextAlignment.End), 1, row);
        grd_prizes.Add(Make("Vincita", "BriceBlack", dim, "FontSmall", TextAlignment.End), 2, row);
        row++;

        for (int i = 0; i < PrizeNames.Length; i++, row++)
        {
            grd_prizes.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grd_prizes.Add(Make(PrizeNames[i], "BriceBlack", yellow, "FontBody"), 0, row);
            pctLabels[i] = Make("", "DoyleRegular", dim, "FontBody", TextAlignment.End);
            grd_prizes.Add(pctLabels[i], 1, row);
            amountLabels[i] = Make("", "BriceBlack", Colors.White, "FontBody", TextAlignment.End);
            grd_prizes.Add(amountLabels[i], 2, row);
        }

        // Separatore + totale
        grd_prizes.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var line = new BoxView { HeightRequest = 2, Color = dim, Margin = new Thickness(0, 4) };
        grd_prizes.Add(line, 0, row);
        Grid.SetColumnSpan(line, 3);
        row++;

        grd_prizes.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grd_prizes.Add(Make("Totale", "BriceBlack", Colors.White, "FontBody"), 0, row);
        grd_prizes.Add(Make("100%", "DoyleRegular", dim, "FontBody", TextAlignment.End), 1, row);
        lbl_total = Make("", "BriceBlack", yellow, "FontBody", TextAlignment.End);
        grd_prizes.Add(lbl_total, 2, row);
    }

    // ---------------------------------------------------------------- comandi

    private async void OnBackClick(object sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void OnClassicClick(object sender, EventArgs e)
    {
        halving = false;
        ApplyScheme();
    }

    private void OnHalvingClick(object sender, EventArgs e)
    {
        halving = true;
        ApplyScheme();
    }

    private void OnBudgetChanged(object? sender, TextChangedEventArgs e) => Recalculate();

    private void ApplyScheme()
    {
        if (Application.Current?.Resources is { } r
            && r.TryGetValue("PillPrimarySmall", out var p) && p is Style primary
            && r.TryGetValue("PillSecondarySmall", out var s) && s is Style secondary)
        {
            btn_classic.Style = halving ? secondary : primary;
            btn_halving.Style = halving ? primary : secondary;
        }

        decimal[] pct = halving ? Halving : Classic;
        for (int i = 0; i < pct.Length; i++)
            pctLabels[i].Text = pct[i].ToString("0.##", It) + "%";

        Recalculate();
    }

    // ---------------------------------------------------------------- calcolo

    private void Recalculate()
    {
        string text = ent_budget.Text ?? "";
        bool empty = string.IsNullOrWhiteSpace(text);
        bool ok = TryParseEuro(text, out decimal budget);
        lbl_error.IsVisible = !empty && !ok;

        if (!ok || budget <= 0)
        {
            foreach (var l in amountLabels)
                l.Text = "–";
            lbl_total.Text = "–";
            return;
        }

        long[] cents = Split(budget, halving ? Halving : Classic);
        for (int i = 0; i < cents.Length; i++)
            amountLabels[i].Text = FormatEuro(cents[i]);
        lbl_total.Text = FormatEuro(cents.Sum());
    }

    /// <summary>Importi in centesimi: ogni premio per difetto ai 10 cent, il resto alla Karatombola.</summary>
    private static long[] Split(decimal budget, decimal[] pct)
    {
        long total = (long)Math.Round(budget * 100m, MidpointRounding.AwayFromZero);
        var result = new long[pct.Length];
        long assigned = 0;
        for (int i = 0; i < pct.Length; i++)
        {
            if (i == KaratombolaIndex) continue;
            decimal share = total * pct[i] / 100m;
            result[i] = (long)Math.Floor(share / 10m) * 10;
            assigned += result[i];
        }
        result[KaratombolaIndex] = total - assigned;
        return result;
    }

    private static string FormatEuro(long cents) => (cents / 100m).ToString("N2", It) + " €";

    /// <summary>
    /// Accetta virgola o punto come separatore decimale ("50,00", "50.5", "1.234,56", "€ 20").
    /// Con un solo tipo di separatore, l'ultimo e' quello decimale.
    /// </summary>
    private static bool TryParseEuro(string text, out decimal value)
    {
        value = 0;
        string s = new string(text.Where(ch => !char.IsWhiteSpace(ch) && ch != '€').ToArray());
        if (s.Length == 0)
            return false;

        int lastSep = Math.Max(s.LastIndexOf(','), s.LastIndexOf('.'));
        string normalized;
        if (lastSep < 0)
            normalized = s;
        else
        {
            string intPart = s.Substring(0, lastSep).Replace(".", "").Replace(",", "");
            string decPart = s.Substring(lastSep + 1);
            normalized = (intPart.Length == 0 ? "0" : intPart) + "." + decPart;
        }

        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
            return false;
        return value < 100_000_000m;
    }
}
