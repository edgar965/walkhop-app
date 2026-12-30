namespace WalkHop;

/// <summary>Schreibt mit, was der Nutzer in der App tut: welche Seite offen ist und welches Element der Finger berührt.
/// Zusammen mit den übrigen Protokollzeilen zeigt das, ob auf einen Tipp etwas folgte (Edgar, 30.12.2026: „Wie kriegst
/// du mit, wenn ich in der App was tue?"). Die Tipps liefern <c>WalkHopAnwendung</c> (iOS) und <c>MainActivity</c>.
///
/// Nur Kennungen und Knopftexte, nie Eingaben: Die Tastatur ist ausgenommen, Textfelder stehen nur mit Kennung da.</summary>
internal static class Bedienung
{
    private const int MaxText = 40;
    private const long VerspaetetAbMs = 500;   // so lange lag die Berührung, bevor die App sie abgeholt hat

    private static readonly object _sperre = new();
    private static string _seite = "Start der App", _ziel = "";
    private static long _zielMs;

    internal static void SeiteGeoeffnet(string adresse)
    {
        // Hinter dem Fragezeichen können Codes und Namen stehen.
        string seite = Kurz(adresse.Split('?')[0].Trim('/'));
        lock (_sperre)
        {
            if (seite == _seite) return;
            _seite = seite;
        }
        Meldung.Notiz("BEDIENUNG", "Seite " + seite);
    }

    internal static void Beruehrt(string ziel, long verspaetetMs)
    {
        ziel = Kurz(ziel);
        lock (_sperre) { _ziel = ziel; _zielMs = Environment.TickCount64; }
        Meldung.Notiz("BEDIENUNG", verspaetetMs >= VerspaetetAbMs
            ? $"Finger auf {ziel}, kam erst nach {verspaetetMs / 1000.0:F1} s an"
            : $"Finger auf {ziel}");
    }

    /// <summary>Seite und letzte Berührung, für die Meldung eines Hängers.</summary>
    internal static string Zuletzt()
    {
        lock (_sperre)
            return _ziel.Length == 0
                ? $"Seite {_seite}, noch keine Berührung"
                : $"Seite {_seite}, zuletzt Finger auf {_ziel} vor {(Environment.TickCount64 - _zielMs) / 1000.0:F0} s";
    }

    private static string Kurz(string text)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= MaxText ? text : text[..MaxText] + "…";
    }
}
