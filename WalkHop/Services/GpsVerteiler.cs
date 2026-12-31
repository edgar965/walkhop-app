namespace WalkHop;

/// <summary>Hier kommt jede GPS-Messung vorbei, egal welche Seite offen ist, auf dem iPhone auch bei gesperrtem Bildschirm.
/// Sie geht an den Weg des Tages und an die Gruppe. Thread-sicher, nie werfend.
///
/// Bis 31.12.2026 schrieb diese Stelle jede Messung in eine 5-MB-Datei; seitdem speichert <see cref="Tagesweg"/> nur
/// noch die Wegpunkte, und nur, wenn der Nutzer das will.</summary>
internal static class GpsVerteiler
{
    internal static void Neu(double lat, double lon, double genauigkeit, DateTimeOffset zeit)
    {
        Tagesweg.Neu(new GpsZeile(zeit, lat, lon, genauigkeit));
        try { GruppenSpur.Neu(lat, lon, genauigkeit, zeit); }
        catch (Exception e) { Meldung.Notiz("GRUPPE", $"Messung: {e.GetType().Name} {e.Message}"); }
    }
}
