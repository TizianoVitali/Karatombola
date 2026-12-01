using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Maui.Audio;

namespace Karatombola;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("Brice-Black.ttf", "BriceBlack");
				fonts.AddFont("WaltographUI.ttf", "Disney");
				fonts.AddFont("Doyle-Regular.ttf", "DoyleRegular");
			});

		// Pillole: CornerRadius 100 sul bottone diventa un'ellisse; il raggio vero e' meta' altezza.
		var pillHooked = new System.Runtime.CompilerServices.ConditionalWeakTable<Button, object>();
		Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("Pill", (handler, view) =>
		{
			if (view is Button b && b.CornerRadius == 100 && !pillHooked.TryGetValue(b, out _))
			{
				pillHooked.Add(b, new object());
				b.SizeChanged += (s, _) =>
				{
					var btn = (Button)s!;
					int r = (int)Math.Max(1, btn.Height / 2);
					if (btn.Height > 0 && btn.CornerRadius != r)
						btn.CornerRadius = r;
				};
			}
		});

#if WINDOWS
		builder.ConfigureLifecycleEvents(events =>
		{
			events.AddWindows(windows => windows.OnWindowCreated(WindowsWindowSetup.Setup));
		});
#endif

		builder.Services.AddSingleton(AudioManager.Current);
#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
