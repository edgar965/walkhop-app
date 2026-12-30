using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;

namespace WalkHop;

/// <summary>Gemeinsamer Handler für Custom-Scheme-Deep-Links <c>walkhop://g/&lt;code&gt;</c>.
/// Die Web-/WhatsApp-Seite verlinkt auf <c>walkhop://g/{code}</c> („In der WalkHop-App öffnen").
/// Beide Plattformen (Android <c>MainActivity</c>, iOS <c>SceneDelegate</c>) reichen die rohe URL an
/// <see cref="Behandeln"/> weiter. Der Code wird geparst und gesäubert. Stimmt der Nutzer zu, tritt die App der Gruppe bei
/// und zeigt die Übersichtskarte (<c>//start</c>).
///
/// Cold-Start (App durch den Link gestartet): die Shell ist evtl. noch nicht bereit. Dann wird der
/// Code in <see cref="_ausstehenderCode"/> zwischengespeichert; <see cref="App"/> ruft beim ersten
/// Erscheinen/Resume <see cref="AusstehendAnwendenAsync"/> nach. Warm-Start (App läuft schon): die Shell
/// ist bereit, die Frage kommt sofort.</summary>
public static class DeepLink
{
    // Zwischengespeicherter Code, falls die Shell beim Cold-Start noch nicht bereit ist.
    private static string? _ausstehenderCode;
    private static Task _lauf = Task.CompletedTask;

    /// <summary>Einstiegspunkt aus dem Plattform-Code (Android-Intent / iOS-SceneDelegate). Parst die URL,
    /// merkt den Code vor und wendet ihn auf dem Main-Thread an. Ungültige/leere URLs werden ignoriert.</summary>
    public static void Behandeln(string? uri)
    {
        var code = CodeAusUri(uri);
        if (string.IsNullOrEmpty(code)) return;   // leerer/ungültiger Code → nichts tun
        _ausstehenderCode = code;
        MainThread.BeginInvokeOnMainThread(() => _ = AusstehendAnwendenAsync());
    }

    /// <summary>Fragt zu einem zwischengespeicherten Link nach der Zustimmung und tritt dann bei. Gibt es noch keine
    /// Seite, bleibt der Code ausstehend und <see cref="App"/> ruft später erneut auf. Start, Resume und Link rufen das
    /// kurz nacheinander auf: Läuft die Frage schon, warten alle auf dieselbe. Nur auf dem Main-Thread.</summary>
    public static Task AusstehendAnwendenAsync()
    {
        if (_lauf.IsCompleted) _lauf = AnwendenAsync();
        return _lauf;
    }

    private static async Task AnwendenAsync()
    {
        try
        {
            while (_ausstehenderCode is { Length: > 0 } code)
            {
                if (await AktuelleSeite.WartenAsync() is not { } seite || Shell.Current is not { } shell) return;
                _ausstehenderCode = null;
                if (GruppenCode.Saeubern(code) != GruppeLive.Code || !GruppenSpur.Zugestimmt)
                {
                    var gruppe = await GruppeService.NameHolenAsync(code);
                    if (!await GruppenZustimmung.FragenAsync(seite, string.IsNullOrEmpty(gruppe) ? code : gruppe)) continue;
                    GruppeLive.Beitreten(code, GruppeLive.Anzeigename());
                }
                await shell.GoToAsync("//start");   // zeigt die Gruppe; harmlos, falls schon dort
            }
        }
        catch (Exception ex) { Meldung.Fehler("Einladung öffnen", ex); }
    }

    /// <summary>Extrahiert den Gruppen-Code aus einer Deep-Link-URL. Robust gegenüber den Formen
    /// <c>walkhop://g/&lt;code&gt;</c>, <c>walkhop:///g/&lt;code&gt;</c> und Varianten mit/ohne Slash
    /// sowie angehängtem <c>?query</c>/<c>#fragment</c>. Liefert den lesbaren Code
    /// (<see cref="GruppenCode.Lesbar"/>) oder <c>null</c>, wenn keiner enthalten ist.</summary>
    public static string? CodeAusUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return null;
        var s = uri.Trim();

        // Schema „walkhop:" (case-insensitiv) abtrennen.
        const string schema = "walkhop:";
        if (s.StartsWith(schema, StringComparison.OrdinalIgnoreCase))
            s = s.Substring(schema.Length);

        // In Pfad-Segmente zerlegen (führende/mehrfache Slashes ignorieren).
        var segmente = s.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (segmente.Length == 0) return null;

        // Optionalen Host „g" überspringen (bei walkhop://g/<code> ist das erste Segment „g").
        int i = string.Equals(segmente[0], "g", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if (i >= segmente.Length) return null;

        // Evtl. ?query / #fragment am Code-Segment abschneiden, dann säubern.
        var roh = segmente[i];
        int schnitt = roh.IndexOfAny(new[] { '?', '#' });
        if (schnitt >= 0) roh = roh.Substring(0, schnitt);

        var code = GruppenCode.Lesbar(roh);
        return code.Length > 0 ? code : null;
    }
}
