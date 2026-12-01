using Karatombola.Utils;

namespace Karatombola;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Light; // il design e' solo chiaro
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());
#if MACCATALYST
		window.Width = 1440;
		window.Height = 900;
		window.MinimumWidth = 1024;
		window.MinimumHeight = 600;
#endif
		UiScale.Attach(window);
		return window;
	}
}
