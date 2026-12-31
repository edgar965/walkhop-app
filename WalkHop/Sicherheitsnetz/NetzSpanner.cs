using System.Runtime.ExceptionServices;

namespace WalkHop;

/// <summary>Hängt das <see cref="Sicherheitsnetz"/> an die Stellen, an denen ein Fehler die App sonst beendet:
/// <list type="bullet">
/// <item>Hauptfaden nach await und aus async void: <see cref="GeschuetzterKontext"/></item>
/// <item>Hintergrundfäden: der Haken von .NET 10</item>
/// <item>Android: jeder Rückruf aus Java, also auch Tippen, Zeitgeber und Zeichnen</item>
/// <item>iOS: jede Berührung, in <c>WalkHopAnwendung.SendEvent</c></item>
/// <item>iOS kennt keinen Haken für alle Rückrufe. Aufträge an den Hauptfaden laufen deshalb über <see cref="Hauptfaden"/>,
/// Zeitgeber und Fenster-Ereignisse über <see cref="Sicherheitsnetz.Geschuetzt"/>.</item>
/// </list></summary>
internal static class NetzSpanner
{
    /// <summary>Auf dem Hauptfaden aufrufen, bevor die erste Seite entsteht. Aufgefangen wird erst nach
    /// <see cref="Sicherheitsnetz.Scharfstellen"/>.</summary>
    internal static void Spannen()
    {
        var kontext = SynchronizationContext.Current;
        if (kontext != null) SynchronizationContext.SetSynchronizationContext(new GeschuetzterKontext(kontext));

        string faeden = "ja";
        try { ExceptionHandling.SetUnhandledExceptionHandler(Sicherheitsnetz.Fangen); }
        catch (InvalidOperationException) { faeden = "nein, schon vergeben"; }
#if ANDROID
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => e.Handled = Sicherheitsnetz.Fangen(e.Exception);
#endif
        Meldung.Notiz("APP", $"Sicherheitsnetz: Hauptfaden {kontext?.GetType().Name ?? "nein"}, Hintergrundfäden {faeden}");
    }
}
