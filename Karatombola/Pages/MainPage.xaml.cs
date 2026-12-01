namespace Karatombola.Pages;

public partial class MainPage : ContentPage
{
	private const double StackWidth = 900;
	private bool? _stacked;

	public MainPage()
	{
		InitializeComponent();
		SizeChanged += OnPageSizeChanged;
		content_grid.SizeChanged += (_, _) => FitPhoto();
		buttons_stack.SizeChanged += (_, _) => FitPhoto();
	}

	private void OnPageSizeChanged(object? sender, EventArgs e)
	{
		if (Width <= 0) return;
		bool stacked = Width < StackWidth;
		if (_stacked == stacked) return;
		_stacked = stacked;

		content_grid.ColumnDefinitions.Clear();
		content_grid.RowDefinitions.Clear();
		if (stacked)
		{
			content_grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			content_grid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
			content_grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			Grid.SetRow(img_home, 0); Grid.SetColumn(img_home, 0);
			Grid.SetRow(buttons_stack, 1); Grid.SetColumn(buttons_stack, 0);
		}
		else
		{
			content_grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			content_grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			content_grid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
			Grid.SetRow(img_home, 0); Grid.SetColumn(img_home, 0);
			Grid.SetRow(buttons_stack, 0); Grid.SetColumn(buttons_stack, 1);
		}
	}

	// Foto a ellisse (6:5): entra nello spazio libero della cella (colonna a sinistra, oppure sopra i bottoni se impilato).
	private void FitPhoto()
	{
		if (content_grid.Width <= 0 || content_grid.Height <= 0) return;
		bool stacked = _stacked == true;
		double availW = stacked ? content_grid.Width : (content_grid.Width - content_grid.ColumnSpacing) / 2;
		double availH = stacked ? content_grid.Height - content_grid.RowSpacing - buttons_stack.Height : content_grid.Height;
		// margine per padding (10), ombra (10) e rotazione
		double w = Math.Min(560, availW - 60), h = w * 5 / 6;
		if (h > availH - 60) { h = availH - 60; w = h * 6 / 5; }
		w = Math.Max(80, w); h = Math.Max(66, h);
		foreach (VisualElement v in new VisualElement[] { img_shadow, img_ring }) { v.WidthRequest = w; v.HeightRequest = h; }
	}

	private async void OnStartClick(object sender, EventArgs e)
	{
		await Navigation.PushAsync(new StartPage());
	}

	private async void OnRulesClick(object sender, EventArgs e)
	{
		await Navigation.PushAsync(new RulesPage());
	}

	private async void OnPrizesClick(object sender, EventArgs e)
	{
		await Navigation.PushAsync(new PrizeCalculatorPage());
	}
}
