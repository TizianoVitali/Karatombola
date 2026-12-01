namespace Karatombola.Pages;

public partial class StartPage : ContentPage
{
	public StartPage()
	{
		InitializeComponent();
		foreach (var cell in new[] { cell_80, cell_90, cell_2000, cell_disney })
			cell.SizeChanged += OnCellSizeChanged;
		covers_grid.SizeChanged += OnCellSizeChanged;
	}

	// Copertina quadrata: lato = min(larghezza card, altezza disponibile sopra nome e bottoni).
	private void OnCellSizeChanged(object? sender, EventArgs e)
	{
		var items = new (Grid cell, ImageButton img, View[] below)[]
		{
			(cell_80, btn_k80, new View[] { lbl_80, btn_play80, btn_listk80 }),
			(cell_90, btn_k90, new View[] { lbl_90, btn_play90, btn_listk90 }),
			(cell_2000, btn_k2000, new View[] { lbl_2000, btn_play2000, btn_listk2000 }),
			(cell_disney, btn_kdisney, new View[] { lbl_disney, btn_playdisney, btn_listkdisney })
		};
		// stessa altezza per i nomi (il font Disney e' piu' basso) cosi' le card restano uguali
		var labels = new[] { lbl_80, lbl_90, lbl_2000, lbl_disney };
		double labelH = 0;
		foreach (var l in labels)
		{
			var keep = l.MinimumHeightRequest; l.MinimumHeightRequest = -1;
			labelH = Math.Max(labelH, l.Measure(double.PositiveInfinity, double.PositiveInfinity).Height);
			l.MinimumHeightRequest = keep;
		}
		foreach (var l in labels) { if (Math.Abs(l.MinimumHeightRequest - labelH) > 0.5) l.MinimumHeightRequest = labelH; l.VerticalTextAlignment = TextAlignment.Center; }
		foreach (var it in items)
		{
			if (it.cell.Width <= 0 || covers_grid.Height <= 0) continue;
			double below = it.cell.RowSpacing * it.below.Length;
			foreach (var v in it.below)
				below += v.Measure(it.cell.Width, double.PositiveInfinity).Height;
			// altezza disponibile = riga della griglia meno padding/bordo della card (la card si adatta al contenuto e resta centrata)
			double availH = covers_grid.Height - 12 - 16 - 8;
			double side = Math.Min(it.cell.Width - 8, availH - below - 8);
			side = Math.Max(40, Math.Min(side, 520));
			if (it.img.Parent is Border ring)
			{
				ring.WidthRequest = side; ring.HeightRequest = side;
				if (ring.Parent is Grid wrap)
					foreach (var shadow in wrap.Children.OfType<Microsoft.Maui.Controls.Shapes.Ellipse>()) { shadow.WidthRequest = side; shadow.HeightRequest = side; }
			}
			it.img.WidthRequest = side;
			it.img.HeightRequest = side;
		}
	}

	private async void OnBackClick(object sender, EventArgs e)
	{
		await Navigation.PopAsync();
	}

	private async void OnChoseClick(object sender, EventArgs e)
	{
		var view = (VisualElement)sender;
		await Navigation.PushAsync(new PlayPage(SongUtil.CategoryFromStyleId(view.ClassId)));
	}

	private async void OnSongListClick(object sender, EventArgs e)
	{
		var view = (VisualElement)sender;
		await Navigation.PushAsync(new SongListPage(SongUtil.CategoryFromStyleId(view.ClassId)));
	}
}
