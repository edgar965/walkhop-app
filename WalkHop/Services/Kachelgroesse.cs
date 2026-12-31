namespace WalkHop;

/// <summary>Geschätzter Speicherbedarf von Kartenkacheln, für die Anzeige vor und nach dem Herunterladen.
/// Gemessen, nicht wieder vorschlagen: ein fester Wert für alle Stufen (bis 31.12.2026: 22 KB). Grobe Kacheln sind
/// größer als feine; Österreich in Stufe 13 stand mit 457 statt rund 870 MB da.
/// Zufallskacheln von OpenTopoMap am 31.12.2026, Mittel je Stufe: 10 bis 13: 33 KB (96 Kacheln aus den Regionen in
/// Deutschland und den Ländern), 14: 24 KB (42), 15: 18 KB (42), 16: 11 KB (30), die feinen nur aus Deutschland.
/// Meer hat fast leere Kacheln, Gebirge volle: Küstenländer werden zu groß geschätzt, Binnenländer etwa ein Viertel zu
/// klein. Slowenien ganz geladen (31.12.2026, 4.868 Kacheln): 203 MB, geschätzt 157 MB.</summary>
public static class Kachelgroesse
{
    /// <summary>Mittel über alle Stufen eines Gebiets bis <paramref name="maxZoom"/>. Jede Stufe hat viermal so viele
    /// Kacheln wie die davor, die feinste zählt also zu drei Vierteln.</summary>
    private static int MittelKb(int maxZoom) => maxZoom switch
    {
        <= 13 => 33,
        14 => 26,
        15 => 20,
        _ => 13,
    };

    /// <summary>Eine Kachel genau dieser Stufe. Stufe 17: 6 KB, 20 Zufallskacheln im Südharz (31.12.2026).</summary>
    public static long JeKachel(int zoom) => 1024 * zoom switch
    {
        <= 13 => 33,
        14 => 24,
        15 => 18,
        16 => 11,
        _ => 6,
    };

    public static long Bytes(int kacheln, int maxZoom) => (long)kacheln * MittelKb(maxZoom) * 1024;
}
