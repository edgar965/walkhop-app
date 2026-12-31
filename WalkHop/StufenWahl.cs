namespace WalkHop;

/// <summary>Frage „Welche Zoomstufe?“ vor einem Download, je Stufe mit der geschätzten Größe. Für Ausschnitt, Tour und
/// Region dieselbe. Nur wenige Stufen (Edgar, 31.12.2026: „Wir brauchen nicht alle Stufen“): Im Kartenstil kommen ab 15
/// Höhenlinien alle 10 m dazu, ab 16 Türme, Ruinen und Parkplätze, ab 17 fast nur noch Hausnummern.</summary>
public static class StufenWahl
{
    /// <summary>Zur Wahl bei Ausschnitt und Tour.</summary>
    public const int Normal = 15, Fein = 16;

    /// <param name="stufen">Zoomstufe und geschätzte Größe in MB, in der Reihenfolge der Anzeige.</param>
    /// <param name="feinAb">Ab dieser Stufe steht „mehr Details“ dabei.</param>
    /// <returns>Gewählte Stufe; 0 = abgebrochen.</returns>
    public static async Task<int> FragenAsync(Page seite, string titel, IEnumerable<(int Stufe, string Mb)> stufen, int feinAb)
    {
        var wahl = stufen.ToDictionary(
            s => L.T(s.Stufe >= feinAb ? "region_wahl_fein" : "region_wahl_normal", s.Stufe, s.Mb), s => s.Stufe);
        var antwort = await seite.DisplayActionSheetAsync(titel, L.T("abbrechen"), null, wahl.Keys.ToArray());
        return antwort != null && wahl.TryGetValue(antwort, out int stufe) ? stufe : 0;
    }

    /// <summary>Dasselbe für <see cref="Normal"/> und <see cref="Fein"/>; gerechnet wird im Hintergrund.</summary>
    public static async Task<int> FragenAsync(Page seite, string titel, Func<int, long> bytes)
    {
        var stufen = await Task.Run(() => new[] { Normal, Fein }.Select(s => (s, Megabyte(bytes(s)))).ToArray());
        return await FragenAsync(seite, titel, stufen, Fein);
    }

    /// <summary>Unter 10 MB mit einer Nachkommastelle: Bei kurzen Touren stünde sonst bei beiden Stufen dieselbe Zahl.</summary>
    public static string Megabyte(long bytes)
    {
        double mb = Math.Max(0.1, bytes / 1024.0 / 1024.0);
        return mb.ToString(mb < 9.95 ? "0.0" : "0");
    }
}
