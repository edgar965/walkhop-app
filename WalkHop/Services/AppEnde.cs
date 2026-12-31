namespace WalkHop;

/// <summary>Beendet die App über den Menüpunkt „App beenden“. Abgemeldet wird dabei nicht (Edgar, 31.12.2026:
/// „Abmelden macht doch keinen Sinn“); das Abmelden steht in den Einstellungen unter Konto.
///
/// Der Punkt ist mehr als das Wegwischen der App: Auf dem iPhone läuft die Ortung im Hintergrund weiter
/// (<c>HintergrundStandort</c>), erst das Ende der App hält sie an. Wegpunkte sind dann schon gespeichert,
/// <see cref="Tagesweg"/> schreibt jeden sofort.</summary>
internal static class AppEnde
{
    internal static void Beenden()
    {
        // Die Zeile unterscheidet im Protokoll das gewollte Ende von einem Absturz.
        Meldung.Notiz("APP", "Beendet über das Menü");
        MainPage.AktiveSitzungBeenden();
#if IOS
        // Application.Quit() schreibt auf iOS nur „iOS does not support programmatically terminating the app“ ins Log
        // (MAUI, ApplicationHandler.iOS.cs, gelesen am 31.12.2026). Apple rät vom Beenden per Code ab (QA1561), das
        // kann bei der Prüfung für den App Store auffallen.
        Environment.Exit(0);
#elif ANDROID
        // Quit() ruft auf Android nach FinishAndRemoveTask() ebenfalls Environment.Exit(0) (MAUI 10.0.20,
        // ApplicationHandler.MapTerminate). Das räumt Speicher ab, den die Zeichenfäden noch benutzen: SIGABRT in
        // hwuiTask0, zählt als Absturz (Emulator, 31.12.2026, _wegwerf/apptest/ende_mehrfach.py). KillProcess räumt nichts ab.
        Platform.CurrentActivity?.FinishAndRemoveTask();
        Android.OS.Process.KillProcess(Android.OS.Process.MyPid());
#else
        Application.Current?.Quit();
#endif
    }
}
