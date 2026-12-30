namespace WalkHop;

/// <summary>Hintergrund der Kopfleiste, wählbar unter Einstellungen → Benutzeroberfläche, Vorgabe weiß (Edgar, 28.12.2026).
/// Die Seiten lesen Grund und Schrift über DynamicResource „KopfGrund“ und „KopfSchrift“.</summary>
public static class Kopffarbe
{
    /// <summary>Kennung (gespeichert und Textschlüssel „kopffarbe_…“) und Farbe; der erste Eintrag ist die Vorgabe.</summary>
    private static readonly (string Name, string Farbe)[] Liste =
    [
        ("weiss", "#ffffff"), ("hellgrau", "#e2e8f0"), ("dunkelblau", "#003153"), ("gruen", "#166534"), ("schwarz", "#0f172a"),
    ];

    public static IEnumerable<string> Namen => Liste.Select(e => e.Name);

    public static Color Farbe(string name) => Color.FromArgb(Liste.First(e => e.Name == name).Farbe);

    public static string Gewaehlt
    {
        get
        {
            var name = Preferences.Get("kopffarbe", Liste[0].Name);
            return Namen.Contains(name) ? name : Liste[0].Name;
        }
        set { Preferences.Set("kopffarbe", value); Anwenden(); }
    }

    /// <summary>Setzt Grund, dazu lesbare Schrift und die Farbe von Uhrzeit und Akku.</summary>
    public static void Anwenden()
    {
        if (Application.Current is not { } app) return;
        var grund = Farbe(Gewaehlt);
        bool dunkel = grund.GetLuminosity() < 0.5;
        app.Resources["KopfGrund"] = grund;
        app.Resources["KopfSchrift"] = dunkel ? Colors.White : Color.FromArgb("#0f172a");
#if IOS
#pragma warning disable CA1422 // Als veraltet markiert, wirkt aber, weil UIViewControllerBasedStatusBarAppearance in Info.plist aus ist.
        UIKit.UIApplication.SharedApplication.SetStatusBarStyle(
            dunkel ? UIKit.UIStatusBarStyle.LightContent : UIKit.UIStatusBarStyle.DarkContent, false);
#pragma warning restore CA1422
#elif ANDROID
        if (Platform.CurrentActivity?.Window is { } fenster)
            AndroidX.Core.View.WindowCompat.GetInsetsController(fenster, fenster.DecorView)!.AppearanceLightStatusBars = !dunkel;
#endif
    }
}
