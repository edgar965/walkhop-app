namespace WalkHop;

// Reiter „Konto“ von außen öffnen: aus der Navigation, vom Limit-Hinweis und aus den Offline-Karten.
public partial class EinstellungenPage
{
    // Beim ersten Öffnen gibt es die Seite noch nicht; OnAppearing holt den Wunsch dann nach.
    private static bool _zumKonto;

    /// <summary>Öffnet Einstellungen → Konto, egal welche Seite gerade zu sehen ist.</summary>
    internal static async Task KontoOeffnenAsync()
    {
        if (Shell.Current is not { } shell) return;
        if (shell.CurrentPage is EinstellungenPage seite) { seite.KontoReiterZeigen(); return; }
        _zumKonto = true;
        await shell.GoToAsync("//einstellungen");
    }

    private void KontoReiterZeigen()
    {
        _zumKonto = false;
        TabWechseln("konto");
        _ = Inhalt.ScrollToAsync(0, 0, false);   // sonst bleibt die Stelle des vorigen, längeren Reiters stehen
    }
}
