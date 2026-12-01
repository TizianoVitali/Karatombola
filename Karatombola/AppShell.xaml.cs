namespace Karatombola;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();

#if WINDOWS
		// Ogni pagina ha il proprio "Indietro": nasconde la freccia indietro della title bar di WinUI.
		HandlerChanged += (_, _) => HideBackButton();
		Navigated += (_, _) => { HideBackButton(); Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(400), HideBackButton); };
#endif
	}

#if WINDOWS
	private void HideBackButton()
	{
		if (Handler?.PlatformView is Microsoft.UI.Xaml.Controls.NavigationView nav)
		{
			nav.IsBackButtonVisible = Microsoft.UI.Xaml.Controls.NavigationViewBackButtonVisible.Collapsed;
			nav.IsBackEnabled = false;
		}
	}
#endif
}
