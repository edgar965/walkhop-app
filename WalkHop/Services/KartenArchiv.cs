namespace WalkHop;

/// <summary>Alle Kartendateien auf dem Gerät als eine Karte. Geöffnet wird beim ersten Zugriff.</summary>
public static class KartenArchiv
{
    private static readonly object _sperre = new();
    private static KartenDatei[]? _offen;

    public static string Ordner => Path.Combine(OfflineKarte.CacheDir, "karten");

    public static byte[]? Kachel(int z, int x, int y)
    {
        foreach (var datei in Offen())
            if (datei.Kachel(z, x, y) is { Length: > 0 } bild) return bild;
        return null;
    }

    /// <summary>Schließt alle Dateien, führt <paramref name="tun"/> aus und liest den Ordner danach neu. Jedes Löschen
    /// läuft hierüber: Unter Windows lässt sich eine offene Datei nicht löschen.</summary>
    public static void Aendern(Action tun)
    {
        lock (_sperre)
        {
            foreach (var datei in _offen ?? []) datei.Dispose();
            _offen = null;
            tun();
        }
    }

    private static KartenDatei[] Offen()
    {
        lock (_sperre) return _offen ??= Oeffnen();
    }

    // Neuere Ausgaben zuerst: Beim Aktualisieren liegen kurz beide da.
    private static KartenDatei[] Oeffnen()
    {
        if (!Directory.Exists(Ordner)) return [];
        var liste = new List<KartenDatei>();
        foreach (var pfad in Directory.EnumerateFiles(Ordner, "*.mbtiles", SearchOption.AllDirectories)
                     .OrderByDescending(Path.GetFileName, StringComparer.Ordinal))
            try { liste.Add(new KartenDatei(pfad)); }
            catch (Exception ex) { Meldung.Notiz("KARTENDATEI", $"{Path.GetFileName(pfad)} unlesbar: {ex.Message}"); }
        return liste.ToArray();
    }
}
