using Microsoft.Maui.Storage;

namespace WalkHop;

/// <summary>Der heute gewanderte Weg, einmal für die ganze App: Die Seiten „Karte" und „Navigation" zeigen dieselbe
/// Spur. Ist „Meine Routen speichern" an, steht jeder Wegpunkt gleich in <see cref="Ordner"/>, und der Weg übersteht einen
/// Neustart. Ist es aus, bleibt der Weg nur im Speicher, und auf dem Gerät landet nichts. Thread-sicher.</summary>
internal static class Tagesweg
{
    private static readonly object _sperre = new();
    private static readonly Tagesspur _spur = new(Einst.RoutenAbstandM);
    private static readonly List<GpsZeile> _wartend = new();   // Messungen, die während des Ladens ankommen
    private static bool _begonnen, _geladen;

    /// <summary>Alle gespeicherten Routen.</summary>
    internal static RoutenOrdner Ordner { get; } = new(Path.Combine(FileSystem.AppDataDirectory, "routen"));

    /// <summary>Ändert sich, sobald es Neues zu zeichnen gibt.</summary>
    internal static int Stand { get { lock (_sperre) return _spur.Stand; } }

    internal static IReadOnlyList<SpurPunkt[]> Linien(DateOnly heute) { lock (_sperre) return _spur.Linien(heute); }

    internal static void Neu(GpsZeile m)
    {
        lock (_sperre)
        {
            if (_geladen) Aufnehmen(m);
            else _wartend.Add(m);
        }
        Laden();
    }

    /// <summary>Liest den Weg seit Mitternacht im Hintergrund ein. Weitere Aufrufe tun nichts.</summary>
    internal static void Laden()
    {
        lock (_sperre)
        {
            if (_begonnen) return;
            _begonnen = true;
        }
        _ = Task.Run(Einlesen);
    }

    /// <summary>Übernimmt einen geänderten Punktabstand aus den Einstellungen.</summary>
    internal static void AbstandGeaendert() { lock (_sperre) _spur.AbstandSetzen(Einst.RoutenAbstandM); }

    /// <summary>Löscht eine Route vom Gerät, die heutige auch von den Karten.</summary>
    internal static void Loeschen(DateOnly tag)
    {
        lock (_sperre)
        {
            Ordner.Loeschen(tag);
            if (tag == Heute) _spur.Leeren();
        }
    }

    internal static DateOnly Heute => DateOnly.FromDateTime(DateTime.Now);

    private static void Einlesen()
    {
        List<SpurPunkt> frueher = [];
        try
        {
            RoutenUebernahme.Ausfuehren(FileSystem.AppDataDirectory, Ordner, Einst.RoutenAbstandM);
            frueher = Ordner.Lesen(Heute);
        }
        catch (Exception e) { Meldung.Notiz("ROUTEN", $"Einlesen: {e.GetType().Name} {e.Message}"); }
        lock (_sperre)
        {
            _spur.Fortsetzen(Heute, frueher);
            foreach (var m in _wartend) Aufnehmen(m);
            _wartend.Clear();
            _geladen = true;
        }
    }

    private static void Aufnehmen(GpsZeile m)
    {
        if (_spur.Neu(m.Lat, m.Lon, m.Genauigkeit, m.Zeit) is not { } punkt || !Einst.RoutenSpeichern) return;
        try { Ordner.Anhaengen(DateOnly.FromDateTime(m.Zeit.LocalDateTime), punkt); }
        catch (Exception e) { Meldung.Notiz("ROUTEN", $"Speichern: {e.GetType().Name} {e.Message}"); }
    }
}
