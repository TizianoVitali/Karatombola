using System.Runtime.InteropServices;
using Karatombola.Pages;
using Karatombola.Utils;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using VirtualKey = Windows.System.VirtualKey;

namespace Karatombola;

/// <summary>
/// Finestra Windows: avvio massimizzato, dimensione minima, F11, scorciatoie di partita,
/// scala UI legata all'area client nativa (dimensione + DPI) e ri-massimizzazione al cambio di monitor.
/// </summary>
internal static class WindowsWindowSetup
{
	private const int MinWidthDip = 1024;
	private const int MinHeightDip = 600;

	public static void Setup(Microsoft.UI.Xaml.Window nativeWindow)
	{
		var appWindow = nativeWindow.AppWindow;
		if (appWindow.Presenter is OverlappedPresenter overlapped)
			overlapped.Maximize();

		_ = new MaximizeKeeper(appWindow, nativeWindow.DispatcherQueue);

		// Al primo Activated il contenuto spesso non ha ancora XamlRoot: senza riprovare, la scala restava
		// quella di default (1 = grafica "ingigantita" su schermi piccoli/DPI alti) finche' la finestra non
		// veniva riattivata cliccando altrove. Si riprova finche' il contenuto e' pronto.
		bool hooked = false;
		int attempts = 0;
		void TryHook()
		{
			if (hooked)
				return;
			if (nativeWindow.Content is not FrameworkElement content || content.XamlRoot is not XamlRoot root)
			{
				if (attempts++ < 200)
					nativeWindow.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, TryHook);
				return;
			}
			hooked = true;

			// XamlRoot.Changed scatta sia al ridimensionamento sia al cambio di RasterizationScale (monitor con DPI diverso).
			root.Changed += (_, _) => OnRootChanged(appWindow, root);
			content.SizeChanged += (_, _) => OnRootChanged(appWindow, root);
			OnRootChanged(appWindow, root);

			// handledEventsToo: un bottone con il focus non deve "mangiare" i tasti.
			content.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) => OnKeyDown(appWindow, e)), true);
		}
		nativeWindow.Activated += (_, _) => TryHook();
		nativeWindow.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, TryHook);
	}

	private static void OnRootChanged(AppWindow appWindow, XamlRoot root)
	{
		// La dimensione minima del presenter e' in pixel fisici: va ricalcolata se cambia il DPI.
		double scale = root.RasterizationScale;
		if (appWindow.Presenter is OverlappedPresenter p)
		{
			int minW = (int)(MinWidthDip * scale), minH = (int)(MinHeightDip * scale);
			if (p.PreferredMinimumWidth != minW) p.PreferredMinimumWidth = minW;
			if (p.PreferredMinimumHeight != minH) p.PreferredMinimumHeight = minH;
		}

		// Area client in DIP: esattamente lo spazio in cui si disegna la UI.
		// Niente controllo su IsHostVisible: all'avvio puo' essere ancora false. Le dimensioni non valide
		// (finestra ridotta a icona) le scarta gia' UiScale.Update.
		UiScale.Update(root.Size.Width, root.Size.Height);
	}

	/// <summary>
	/// Trascinare una finestra massimizzata su un altro monitor la "ripristina" (Windows la stacca dal
	/// massimizzato e conserva la dimensione in DIP): a spostamento concluso, se era massimizzata e il
	/// monitor e' cambiato, la ri-massimizza sul nuovo schermo.
	/// </summary>
	private sealed class MaximizeKeeper
	{
		private readonly AppWindow appWindow;
		private readonly DispatcherQueueTimer timer;
		private ulong displayId;
		private bool keepMaximized = true;

		public MaximizeKeeper(AppWindow appWindow, DispatcherQueue queue)
		{
			this.appWindow = appWindow;
			displayId = CurrentDisplay();
			timer = queue.CreateTimer();
			timer.Interval = TimeSpan.FromMilliseconds(300);
			timer.IsRepeating = false;
			timer.Tick += (_, _) => Settle();
			appWindow.Changed += OnChanged;
		}

		private void OnChanged(AppWindow sender, AppWindowChangedEventArgs e)
		{
			if (e.DidPositionChange || e.DidSizeChange || e.DidPresenterChange)
			{
				timer.Stop();
				timer.Start();
			}
		}

		private void Settle()
		{
			// Trascinamento ancora in corso: aspetta il rilascio.
			if (IsMouseButtonDown())
			{
				timer.Start();
				return;
			}
			if (appWindow.Presenter is not OverlappedPresenter p)
				return; // schermo intero: gestito da F11

			ulong id = CurrentDisplay();
			bool movedToOtherDisplay = id != displayId;
			displayId = id;

			switch (p.State)
			{
				case OverlappedPresenterState.Maximized:
					keepMaximized = true;
					break;
				case OverlappedPresenterState.Restored:
					if (movedToOtherDisplay && keepMaximized)
						p.Maximize();
					else
						keepMaximized = false; // ripristinata/ridimensionata dall'utente sullo stesso schermo
					break;
			}
		}

		private ulong CurrentDisplay() =>
			DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest)?.DisplayId.Value ?? 0;

		private static bool IsMouseButtonDown() =>
			(GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0;

		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int vKey);
	}

	private static void OnKeyDown(AppWindow appWindow, KeyRoutedEventArgs e)
	{
		if (e.Key == VirtualKey.F11)
		{
			ToggleFullScreen(appWindow);
			e.Handled = true;
			return;
		}

		if (e.Key is not (VirtualKey.Space or VirtualKey.N or VirtualKey.Right or VirtualKey.Escape))
			return;

		var shell = Shell.Current;
		if (shell == null || shell.Navigation.ModalStack.Count > 0 || shell.CurrentPage is not PlayPage play || play.IsModalOpen)
			return;

		switch (e.Key)
		{
			case VirtualKey.Space: play.TogglePlayPause(); break;
			case VirtualKey.N:
			case VirtualKey.Right: play.Next(); break;
			case VirtualKey.Escape: play.RequestExit(); break;
		}
		e.Handled = true;
	}

	private static void ToggleFullScreen(AppWindow appWindow)
	{
		if (appWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
		{
			appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
			if (appWindow.Presenter is OverlappedPresenter p)
				p.Maximize();
		}
		else
		{
			appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
		}
	}
}
