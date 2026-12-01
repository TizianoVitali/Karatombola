namespace Karatombola.Utils;

/// <summary>
/// Calcola un fattore di scala dalla dimensione della finestra (riferimento 1920x1080 DIP)
/// e aggiorna le risorse dinamiche usate dagli stili Kara* (FontHero, FontTitle, ...).
/// </summary>
public static class UiScale
{
    private const double RefWidth = 1920;
    private const double RefHeight = 1080;
    private const double MinFactor = 0.6;
    private const double MaxFactor = 1.6;

    private static double lastFactor = -1;

    public static double Factor { get; private set; } = 1;

    /// <summary>Sollevato (sul thread UI) dopo che il fattore e le risorse dinamiche sono cambiati.</summary>
    public static event EventHandler? Changed;

    public static void Attach(Window window)
    {
#if !WINDOWS
        window.SizeChanged += (_, _) => Update(window.Width, window.Height);
#endif
        // Su Windows la sorgente e' l'area client nativa (XamlRoot.Size, in DIP, aggiornata anche
        // al cambio di monitor/DPI): la collega WindowsWindowSetup.
        Update(window.Width, window.Height);
    }

    public static void Update(double width, double height)
    {
        double f = 1;
        if (width > 0 && height > 0 && !double.IsInfinity(width) && !double.IsInfinity(height))
            f = Math.Clamp(Math.Min(width / RefWidth, height / RefHeight), MinFactor, MaxFactor);
        else if (lastFactor > 0)
            return; // dimensione non valida (finestra ridotta a icona / non ancora misurata): tiene la scala attuale
        f = Math.Round(f, 2);

        if (f == lastFactor)
            return;

        var r = Application.Current?.Resources;
        if (r == null)
            return;

        lastFactor = f;
        Factor = f;

        r["FontHero"] = Math.Round(110 * f);
        r["FontTitle"] = Math.Round(70 * f);
        r["FontLarge"] = Math.Round(48 * f);
        r["FontBody"] = Math.Round(30 * f);
        r["FontSmall"] = Math.Round(22 * f);
        r["FontGiant"] = Math.Round(96 * f);
        r["FontCountdown"] = Math.Round(220 * f);
        r["OutlineWidth"] = Math.Max(2, Math.Round(4 * f));
        r["ShadowOffset"] = Math.Max(3, Math.Round(6 * f));
        r["PillBorder"] = Math.Max(2, Math.Round(3 * f));
        r["IconSize"] = Math.Round(90 * f);
        r["CoverSize"] = Math.Round(340 * f);
        r["ButtonBorder"] = Math.Max(2, Math.Round(6 * f));
        r["ButtonPadding"] = new Thickness(Math.Round(28 * f), Math.Round(14 * f));
        r["PagePadding"] = new Thickness(Math.Round(48 * f), Math.Round(32 * f));
        r["CardPadding"] = new Thickness(Math.Round(32 * f), Math.Round(24 * f));

        Changed?.Invoke(null, EventArgs.Empty);
    }
}
