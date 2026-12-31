using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;
#if ANDROID && DEBUG
using Android.Webkit;
#endif

namespace WalkHop;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		Protokoll.Registrieren();   // Logging/Crash-Handler sicher initialisieren (ModuleInitializer ist auf Android unzuverlässig)
		NetzSpanner.Spannen();      // ein Fehler beendet nur die eine Aktion, nicht die App
		HaengerWache.Starten();     // vor allem anderen, was hängen kann
		RoutingSpeicher.Registrieren();   // heruntergeladene Straßennetze und Ortslisten
#if IOS
		AbsturzMelder.Registrieren();     // Absturzberichte, die iOS selbst schreibt
		ValhallaGeraet.Registrieren();    // Routen auf dem Gerät; Android folgt
		TastaturLeiste.Registrieren();   // „Fertig" über der Tastatur
#endif
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseSkiaSharp()          // Mapsui rendert die native Karte über SkiaSharp
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if ANDROID
		// GPU-Rendering der Karte erzwingen (SKGLView statt CPU-SKCanvasView). Mapsui lässt GPU auf
		// MAUI per Default aus, weil SkiaSharp.Views.Maui KEINEN SKGLView-Handler registriert. Wir
		// liefern das GL-Rendering über den Kompatibilitäts-Renderer nach. Ohne GPU ruckelt der
		// Pinch-Zoom auf schwacher Hardware (CPU-Rendering jedes Frame).
		//
		// Nur Android. Gemessen, nicht wieder vorschlagen: Auf iOS (Build 43, iOS 27.2.1, 29.12.2026) fror sie
		// damit um 14:17 und 15:35 (beide Karten) ein; je fünf direkte Aufrufe von ForceUpdate brachten kein Bild mehr, obwohl
		// GPS und Knöpfe weiterliefen (App-Protokolle 20261229_151744, _163521, _163549 auf dem Server). Der Weg
		// läuft dort über das veraltete OpenGL ES (GLKView). Mapsui 4.1.8 schaltet ihn für iOS selbst ab:
		// „3d rendering does not work on ios 17.5 with 2.88.8 skiasharp" (MapControl.UseGPU).
		Mapsui.UI.Maui.MapControl.UseGPU = true;
		builder.ConfigureMauiHandlers(handlers =>
			handlers.AddHandler(typeof(SkiaSharp.Views.Maui.Controls.SKGLView),
				typeof(SkiaSharp.Views.Maui.Controls.Compatibility.SKGLViewRenderer)));
#endif

#if ANDROID && DEBUG
		// Nur Debug: Der einzige WebView ist der Selbsttest (TestPage). Ihn so
		// konfigurieren, dass die spin1more-Navigation darin läuft (JavaScript,
		// DOM-Storage, Web-Geolocation). Im Release gibt es keinen WebView.
		Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("spin1more-webview", (handler, view) =>
		{
			var wv = handler.PlatformView;
			wv.Settings.JavaScriptEnabled = true;
			wv.Settings.DomStorageEnabled = true;
			wv.Settings.SetGeolocationEnabled(true);
			wv.Settings.MediaPlaybackRequiresUserGesture = false;
			wv.SetWebChromeClient(new SpinWebChromeClient());
		});
#endif

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
