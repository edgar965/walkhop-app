using Microsoft.Maui.Networking;

namespace WalkHop;

/// <summary>Hält die Routen im Konto auf dem Stand des Geräts, wenn „Auch auf dem Server speichern" an ist. Ohne diesen
/// Schalter geht keine Route hinaus; nur versprochene Löschungen holt der Abgleich trotzdem nach.
///
/// Das Gerät ist maßgeblich: Laufen zwei Handys am selben Tag mit demselben Konto, gilt die zuletzt gesendete Route.</summary>
internal static class RoutenAbgleich
{
    // Der heutige Tag wächst ständig. Öfter zu senden kostet Mobilfunk und bringt nichts, denn er geht jedes Mal ganz hinaus.
    private const long HeuteAbstandMs = 15 * 60_000;

    private static readonly SemaphoreSlim _einer = new(1, 1);
    private static long _heuteGesendetMs = -HeuteAbstandMs;

    internal static RoutenDienst Dienst { get; } = new(AppConfig.ApiBase, () => Auth.Token);

    /// <summary>Das anonyme Geräte-Konto zählt nicht: Nach einer Neuinstallation käme niemand mehr an die Routen heran.</summary>
    internal static bool KontoDa => Auth.Angemeldet && !Auth.Anonym;

    /// <summary>Startet den Abgleich im Hintergrund; läuft schon einer, passiert nichts.</summary>
    internal static void Anstossen() => _ = Task.Run(AbgleichenAsync);

    private static async Task AbgleichenAsync()
    {
        if (!KontoDa || !await _einer.WaitAsync(0)) return;
        try
        {
            foreach (var tag in Tagesweg.Ordner.AmServerZuLoeschen())
                if (await Dienst.LoeschenAsync(tag)) Tagesweg.Ordner.AmServerGeloescht(tag);
                else return;   // kein Netz: beim nächsten Mal weiter
            if (!Einst.RoutenAufServer || (Einst.FotosNurWlan && !ImWlan())) return;
            foreach (var (tag, eintrag) in Tagesweg.Ordner.Liste())
            {
                if (eintrag.Meter <= 0 || eintrag.Gesendet == eintrag.Fassung) continue;
                bool heute = tag == Tagesweg.Heute;
                if (heute && eintrag.AufServer && Environment.TickCount64 - _heuteGesendetMs < HeuteAbstandMs) continue;
                // Mitten im Hochladen kann der Nutzer den Schalter ausmachen oder die Route löschen.
                if (!Einst.RoutenAufServer || !Tagesweg.Ordner.Hat(tag)) continue;
                if (!await Dienst.SendenAsync(tag, eintrag, Tagesweg.Ordner.Lesen(tag))) return;
                if (heute) _heuteGesendetMs = Environment.TickCount64;
                Tagesweg.Ordner.Aendern(tag, e => Gesendet(tag, e, eintrag.Fassung));
            }
        }
        catch (Exception ex) { Meldung.Nebenbei("Routen abgleichen", ex); }
        finally { _einer.Release(); }
    }

    // Wurde die Route während des Sendens gelöscht, liegt sie jetzt trotzdem auf dem Server und muss dort noch weg.
    private static RoutenEintrag Gesendet(DateOnly tag, RoutenEintrag jetzt, string fassung)
        => Tagesweg.Ordner.Hat(tag) ? jetzt with { Gesendet = fassung } : new RoutenEintrag { AmServerLoeschen = true };

    /// <summary>Nimmt alle Tagesrouten vom Server. Wartet einen laufenden Abgleich ab, sonst legte er sie wieder ab.</summary>
    internal static async Task<bool> ServerLeerenAsync()
    {
        await _einer.WaitAsync();
        try
        {
            if (!await Dienst.AllesLoeschenAsync()) return false;
            Tagesweg.Ordner.ServerVergessen();
            return true;
        }
        finally { _einer.Release(); }
    }

    /// <summary>Vor dem Abmelden: holt versprochene Löschungen nach und löst das Gerät vom Konto. Sonst gingen die Routen
    /// in das nächste Konto auf diesem Handy, ohne dass dessen Besitzer gefragt wurde.</summary>
    internal static async Task VorAbmeldenAsync()
    {
        Einst.RoutenAufServer = false;   // beendet auch einen laufenden Abgleich nach der nächsten Route
        await _einer.WaitAsync();
        try
        {
            foreach (var tag in Tagesweg.Ordner.AmServerZuLoeschen())
                if (!KontoDa || !await Dienst.LoeschenAsync(tag)) break;
            Tagesweg.Ordner.ServerVergessen();
        }
        catch (Exception ex) { Meldung.Nebenbei("Routen vom Konto lösen", ex); }
        finally { _einer.Release(); }
    }

    // Scheitert die Abfrage, wird nicht gewartet, sonst bliebe der Abgleich für immer hängen.
    private static bool ImWlan()
    {
        try { return Connectivity.Current.ConnectionProfiles.Any(p => p is ConnectionProfile.WiFi or ConnectionProfile.Ethernet); }
        catch (Exception ex) { Meldung.Nebenbei("WLAN abfragen", ex); return true; }
    }
}
