// XAML: xmlns:c="clr-namespace:Karatombola.Controls"
//   <c:OutlinedLabel Text="Titolo" FontSize="{DynamicResource FontHero}" StrokeWidth="{DynamicResource OutlineWidth}"
//                    ShadowOffset="{DynamicResource ShadowOffset}" />
// Karaoke: StartKaraoke(TimeSpan) / StopKaraoke() / ResetKaraoke(); oppure bind di FillProgress (0..1).
// MeasureTextWidth() = larghezza del solo testo (senza contorno/ombra), utile per lo scorrimento dei titoli lunghi.
using Microsoft.Maui.Controls.Shapes;

namespace Karatombola.Controls;

/// <summary>Testo bianco con contorno nero, ombra piena e riempimento "karaoke" opzionale.</summary>
public class OutlinedLabel : ContentView
{
    private const string KaraokeAnimation = "OutlinedLabelKaraoke";

    public static readonly BindableProperty TextProperty = Prop<string?>(nameof(Text), null);
    public static readonly BindableProperty FontSizeProperty = Prop(nameof(FontSize), 48d);
    public static readonly BindableProperty FontFamilyProperty = Prop<string?>(nameof(FontFamily), "BriceBlack");
    public static readonly BindableProperty TextColorProperty = Prop<Color>(nameof(TextColor), Colors.White);
    public static readonly BindableProperty StrokeColorProperty = Prop<Color>(nameof(StrokeColor), Colors.Black);
    public static readonly BindableProperty StrokeWidthProperty = Prop(nameof(StrokeWidth), 4d);
    public static readonly BindableProperty ShadowOffsetProperty = Prop(nameof(ShadowOffset), 6d);
    public static readonly BindableProperty HorizontalTextAlignmentProperty = Prop(nameof(HorizontalTextAlignment), TextAlignment.Start);
    public static readonly BindableProperty LineBreakModeProperty = Prop(nameof(LineBreakMode), LineBreakMode.NoWrap);
    public static readonly BindableProperty MaxLinesProperty = Prop(nameof(MaxLines), 1);
    public static readonly BindableProperty FillColorProperty = Prop<Color>(nameof(FillColor), Color.FromArgb("#FFE14D"));
    public static readonly BindableProperty FillProgressProperty = BindableProperty.Create(nameof(FillProgress), typeof(double), typeof(OutlinedLabel), 0d,
        propertyChanged: (b, _, _) => ((OutlinedLabel)b).UpdateClip());

    private static BindableProperty Prop<T>(string name, T def) =>
        BindableProperty.Create(name, typeof(T), typeof(OutlinedLabel), def,
            propertyChanged: (b, _, _) => ((OutlinedLabel)b).Refresh());

    // 16 direzioni su un cerchio: contorno liscio anche agli angoli (con 8 copie gli angoli risultavano a punta).
    private static readonly (double X, double Y)[] Dirs = Enumerable.Range(0, 16)
        .Select(i => (Math.Cos(i * Math.PI / 8), Math.Sin(i * Math.PI / 8))).ToArray();

    private readonly Grid grid = new() { IsClippedToBounds = false };
    private readonly List<Label> strokes = new();
    private readonly Label shadow;
    private readonly Label main;
    private readonly Label fill;

    public OutlinedLabel()
    {
        foreach (var _ in Dirs)
            strokes.Add(NewLabel());
        shadow = NewLabel();
        main = NewLabel();
        fill = NewLabel();
        foreach (var l in strokes) grid.Add(l);
        grid.Add(shadow);
        grid.Add(main);
        grid.Add(fill);
        Content = grid;
        IsClippedToBounds = false;
        fill.SizeChanged += (_, _) => UpdateClip();
        Refresh();
    }

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
    public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }
    public Color TextColor { get => (Color)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }
    public Color StrokeColor { get => (Color)GetValue(StrokeColorProperty); set => SetValue(StrokeColorProperty, value); }
    public double StrokeWidth { get => (double)GetValue(StrokeWidthProperty); set => SetValue(StrokeWidthProperty, value); }
    public double ShadowOffset { get => (double)GetValue(ShadowOffsetProperty); set => SetValue(ShadowOffsetProperty, value); }
    public TextAlignment HorizontalTextAlignment { get => (TextAlignment)GetValue(HorizontalTextAlignmentProperty); set => SetValue(HorizontalTextAlignmentProperty, value); }
    public LineBreakMode LineBreakMode { get => (LineBreakMode)GetValue(LineBreakModeProperty); set => SetValue(LineBreakModeProperty, value); }
    public int MaxLines { get => (int)GetValue(MaxLinesProperty); set => SetValue(MaxLinesProperty, value); }
    public Color FillColor { get => (Color)GetValue(FillColorProperty); set => SetValue(FillColorProperty, value); }
    /// <summary>0..1: frazione del testo gia' riempita con FillColor.</summary>
    public double FillProgress { get => (double)GetValue(FillProgressProperty); set => SetValue(FillProgressProperty, value); }

    private static Label NewLabel() => new() { InputTransparent = true, Padding = 0 };

    private void Refresh()
    {
        double sw = Math.Max(0, StrokeWidth), so = Math.Max(0, ShadowOffset);
        // margine extra a destra: i glifi di Brice sporgono oltre l'avanzamento misurato
        double overhang = Math.Round(FontSize * 0.06);
        grid.Padding = new Thickness(sw, sw, sw + so + overhang, sw + so);

        void Setup(Label l, Color color, double tx, double ty)
        {
            l.Text = Text;
            l.FontSize = FontSize;
            l.FontFamily = FontFamily;
            l.TextColor = color;
            l.HorizontalTextAlignment = HorizontalTextAlignment;
            l.LineBreakMode = LineBreakMode;
            l.MaxLines = MaxLines;
            l.TranslationX = tx;
            l.TranslationY = ty;
        }

        for (int i = 0; i < Dirs.Length; i++)
            Setup(strokes[i], StrokeColor, Dirs[i].X * sw, Dirs[i].Y * sw);
        Setup(shadow, StrokeColor, so, so);
        Setup(main, TextColor, 0, 0);
        Setup(fill, FillColor, 0, 0);
        UpdateClip();
    }

    private void UpdateClip()
    {
        double p = Math.Clamp(FillProgress, 0, 1);
        if (p <= 0 || string.IsNullOrEmpty(Text))
        {
            fill.Clip = new RectangleGeometry(new Rect(0, 0, 0, 0));
            return;
        }
        double tw = MeasureTextWidth();
        double lw = fill.Width > 0 ? fill.Width : tw;
        double x = HorizontalTextAlignment switch
        {
            TextAlignment.Center => Math.Max(0, (lw - tw) / 2),
            TextAlignment.End => Math.Max(0, lw - tw),
            _ => 0
        };
        double h = fill.Height > 0 ? fill.Height : FontSize * 3;
        fill.Clip = new RectangleGeometry(new Rect(x, -FontSize, p * tw, h + FontSize * 2));
    }

    /// <summary>Larghezza naturale del solo testo (senza contorno/ombra), su una riga.</summary>
    public double MeasureTextWidth()
    {
        if (string.IsNullOrEmpty(Text))
            return 0;
        // misura sul label gia' collegato (un Label senza handler restituisce 0)
        return main.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
    }

    public void StartKaraoke(TimeSpan duration)
    {
        this.AbortAnimation(KaraokeAnimation);
        FillProgress = 0;
        new Animation(v => FillProgress = v, 0, 1, Easing.Linear)
            .Commit(this, KaraokeAnimation, 16, (uint)Math.Max(1, duration.TotalMilliseconds), Easing.Linear);
    }

    /// <summary>Ferma l'animazione lasciando il riempimento dov'e'.</summary>
    public void StopKaraoke() => this.AbortAnimation(KaraokeAnimation);

    public void ResetKaraoke()
    {
        this.AbortAnimation(KaraokeAnimation);
        FillProgress = 0;
    }
}
