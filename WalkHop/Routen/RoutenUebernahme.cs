using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace WalkHop;

/// <summary>Übernimmt einmalig, was ältere App-Fassungen auf dem Gerät aufgezeichnet haben, in den <see cref="RoutenOrdner"/>
/// und löscht die alten Dateien danach. Ohne das Löschen lägen dort Standorte, die in der Liste nicht zu sehen und nicht zu
/// löschen sind. Bis 31.12.2026 waren das <c>gps_track.jsonl</c> (jede Messung, höchstens 5 MB) und
/// <c>aufnahmen/</c> (Wege, solange die Seite „Navigation" offen war).
///
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public static class RoutenUebernahme
{
    public static void Ausfuehren(string datenOrdner, RoutenOrdner ziel, double abstandM)
    {
        Messungen(Path.Combine(datenOrdner, "gps_track.jsonl"), ziel, abstandM);
        // Danach, denn die Messungen haben Zeiten: Gibt es für einen Tag beides, sind sie die bessere Quelle.
        Aufnahmen(Path.Combine(datenOrdner, "aufnahmen"), ziel, abstandM);
    }

    private static void Messungen(string datei, RoutenOrdner ziel, double abstandM)
    {
        if (!File.Exists(datei)) return;
        var spur = new Tagesspur(abstandM);
        var jeTag = new SortedDictionary<DateOnly, List<SpurPunkt>>();
        using (var leser = new StreamReader(datei))
            foreach (var m in GpsZeile.Lesen(leser, DateTimeOffset.UnixEpoch))
                if (spur.Neu(m.Lat, m.Lon, m.Genauigkeit, m.Zeit) is { } punkt)
                {
                    var tag = DateOnly.FromDateTime(m.Zeit.LocalDateTime);
                    if (!jeTag.TryGetValue(tag, out var punkte)) jeTag[tag] = punkte = new List<SpurPunkt>();
                    punkte.Add(punkt);
                }
        Ablegen(jeTag, ziel);
        File.Delete(datei);
    }

    private static void Aufnahmen(string ordner, RoutenOrdner ziel, double abstandM)
    {
        string wege = Path.Combine(ordner, "tracks"), wartend = Path.Combine(ordner, "pending");
        if (Directory.Exists(wege))
        {
            var jeTag = new SortedDictionary<DateOnly, List<SpurPunkt>>();
            var gelesen = new List<string>();
            foreach (var datei in Directory.GetFiles(wege, "track-*.gpx").Order(StringComparer.Ordinal))
            {
                if (Gpx(datei, abstandM) is not { } weg) continue;
                gelesen.Add(datei);
                var tag = DateOnly.FromDateTime(weg.Ende);
                if (!jeTag.TryGetValue(tag, out var punkte)) jeTag[tag] = punkte = new List<SpurPunkt>();
                punkte.AddRange(weg.Punkte);
            }
            Ablegen(jeTag, ziel);
            gelesen.ForEach(File.Delete);
        }
        // Dieselben Wege noch einmal, zum Hochladen gedacht. Ohne Zustimmung geht nichts mehr an den Server.
        if (Directory.Exists(wartend))
            foreach (var datei in Directory.GetFiles(wartend, "track-*.json")) File.Delete(datei);
    }

    // Ein Tag, der schon eine Datei hat, bleibt, wie er ist: Dort kann seit einem abgebrochenen Versuch Neues stehen.
    private static void Ablegen(SortedDictionary<DateOnly, List<SpurPunkt>> jeTag, RoutenOrdner ziel)
    {
        foreach (var (tag, punkte) in jeTag)
            if (punkte.Count > 1 && !ziel.Hat(tag)) ziel.Ablegen(tag, punkte);
    }

    // Die GPX-Dateien kennen nur das Ende (im Dateinamen). Alle Punkte bekommen diese Zeit; darum hat die Route später keine
    // Gehzeit, und eine Autofahrt mit offener Navigation ist nicht zu erkennen.
    private static (DateTime Ende, List<SpurPunkt> Punkte)? Gpx(string datei, double abstandM)
    {
        if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(datei)["track-".Length..], "yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var ende)) return null;
        long zeit = new DateTimeOffset(ende).ToUnixTimeSeconds();
        var punkte = new List<SpurPunkt>();
        try
        {
            foreach (var e in XDocument.Load(datei).Descendants().Where(e => e.Name.LocalName == "trkpt"))
            {
                double lat = Grad(e, "lat"), lon = Grad(e, "lon");
                if (punkte.Count > 0 && NavGeo.Haversine(punkte[^1].Lat, punkte[^1].Lon, lat, lon) < abstandM) continue;
                punkte.Add(new SpurPunkt(zeit, lat, lon, punkte.Count == 0));
            }
        }
        catch (Exception ex) when (ex is XmlException or FormatException)
        {
            Meldung.Notiz("ROUTEN", $"{Path.GetFileName(datei)} nicht übernommen: {ex.Message}");
            return null;
        }
        return (ende, punkte);
    }

    private static double Grad(XElement e, string name)
        => double.Parse(e.Attribute(name)?.Value ?? throw new FormatException(name + " fehlt"), CultureInfo.InvariantCulture);
}
