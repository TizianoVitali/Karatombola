// XAML: xmlns:c="clr-namespace:Karatombola.Controls"
//   <c:Equalizer HeightRequest="{DynamicResource IconSize}" IsPlaying="{Binding IsPlaying}" BarCount="4" />
// L'altezza delle barre e' relativa all'HeightRequest (o all'altezza reale) del controllo.
namespace Karatombola.Controls;

/// <summary>Barrette nere che "ballano" mentre il brano suona.</summary>
public class Equalizer : ContentView
{
    public static readonly BindableProperty BarCountProperty = BindableProperty.Create(nameof(BarCount), typeof(int), typeof(Equalizer), 4,
        propertyChanged: (b, _, _) => ((Equalizer)b).Rebuild());
    public static readonly BindableProperty BarColorProperty = BindableProperty.Create(nameof(BarColor), typeof(Color), typeof(Equalizer), Colors.Black,
        propertyChanged: (b, _, _) => ((Equalizer)b).Rebuild());
    public static readonly BindableProperty BarWidthProperty = BindableProperty.Create(nameof(BarWidth), typeof(double), typeof(Equalizer), 10d,
        propertyChanged: (b, _, _) => ((Equalizer)b).Rebuild());
    public static readonly BindableProperty IsPlayingProperty = BindableProperty.Create(nameof(IsPlaying), typeof(bool), typeof(Equalizer), false,
        propertyChanged: (b, _, _) => ((Equalizer)b).UpdateTimer());

    private readonly Grid grid = new() { ColumnSpacing = 4, VerticalOptions = LayoutOptions.End };
    private readonly List<BoxView> bars = new();
    private IDispatcherTimer? timer;
    private readonly DateTime start = DateTime.UtcNow;

    public Equalizer()
    {
        Content = grid;
        Rebuild();
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) => StopTimer();
        SizeChanged += (_, _) => Tick();
    }

    public int BarCount { get => (int)GetValue(BarCountProperty); set => SetValue(BarCountProperty, value); }
    public Color BarColor { get => (Color)GetValue(BarColorProperty); set => SetValue(BarColorProperty, value); }
    /// <summary>Larghezza di ogni barretta (DIP).</summary>
    public double BarWidth { get => (double)GetValue(BarWidthProperty); set => SetValue(BarWidthProperty, value); }
    public bool IsPlaying { get => (bool)GetValue(IsPlayingProperty); set => SetValue(IsPlayingProperty, value); }

    private double TotalHeight => Height > 0 ? Height : (HeightRequest > 0 ? HeightRequest : 40);

    private void Rebuild()
    {
        grid.Clear();
        grid.ColumnDefinitions.Clear();
        bars.Clear();
        for (int i = 0; i < Math.Max(1, BarCount); i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            var bar = new BoxView
            {
                Color = BarColor, CornerRadius = 2, WidthRequest = BarWidth,
                VerticalOptions = LayoutOptions.End
            };
            bars.Add(bar);
            grid.Add(bar, i, 0);
        }
        Tick();
    }

    private void UpdateTimer()
    {
        if (IsPlaying && Handler != null)
        {
            if (timer == null)
            {
                timer = Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromMilliseconds(60);
                timer.Tick += (_, _) => Tick();
            }
            if (!timer.IsRunning) timer.Start();
        }
        else
        {
            StopTimer();
            Tick();
        }
    }

    private void StopTimer()
    {
        if (timer?.IsRunning == true) timer.Stop();
    }

    private void Tick()
    {
        double h = TotalHeight;
        double t = (DateTime.UtcNow - start).TotalSeconds;
        for (int i = 0; i < bars.Count; i++)
        {
            double frac = IsPlaying
                ? 0.25 + 0.75 * Math.Abs(Math.Sin(t * (3.0 + i * 1.3) + i * 1.7))
                : 0.2;
            bars[i].HeightRequest = Math.Max(2, h * frac);
        }
    }
}
