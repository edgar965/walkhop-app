using BruTile;

namespace WalkHop;

/// <summary>Ausschnitt und Zoomstufen einer Offline-Karte: genau die Kacheln, die ihr Download holt.</summary>
/// <param name="Weg">Gesetzt bei Touren: Stützpunkte (lat, lon) des Weges. Dann gilt der Streifen von
/// <paramref name="Km"/> je Seite, nicht das ganze Rechteck. Pakete von vor dem 31.12.2026 haben keinen.</param>
public record OfflineGebiet(double MinLon, double MinLat, double MaxLon, double MaxLat,
                            int MinZoom, int MaxZoom, int MaxKacheln, double[][]? Weg = null, double Km = 0)
{
    // Nur Notbremse: Eine Tour von 80 km braucht mit 10 km Streifen rund 2.700 Kacheln.
    private const int MaxKachelnStreifen = 20000;

    public static OfflineGebiet Von(KartenRegion r, int stufe) => new(r.MinLon, r.MinLat, r.MaxLon, r.MaxLat,
        OfflineManager.RegionMinZoom, stufe, OfflineManager.MaxKachelnRegion);

    public static OfflineGebiet Entlang(List<(double lat, double lon)> route, double km, int stufe)
    {
        var weg = Streifen.Stuetzpunkte(route);
        double hoch = km / 110.54, breit = hoch / Math.Max(0.1, Math.Cos(route[0].lat * Math.PI / 180));
        return new(weg.Min(p => p.lon) - breit, weg.Min(p => p.lat) - hoch, weg.Max(p => p.lon) + breit, weg.Max(p => p.lat) + hoch,
            Streifen.MinZoom, stufe, MaxKachelnStreifen,
            weg.Select(p => new[] { Math.Round(p.lat, 5), Math.Round(p.lon, 5) }).ToArray(), km);
    }

    /// <summary>Kacheln in der Reihenfolge und mit dem Deckel, mit denen <see cref="OfflineKarte.DownloadAsync"/> sie holt.</summary>
    public IEnumerable<TileInfo> Kacheln(ITileSchema schema) => Alle(schema).Take(MaxKacheln);

    /// <summary>Zahl und geschätzte Größe der Kacheln, je Stufe gerechnet.</summary>
    public (int Kacheln, long Bytes) Schaetzung(ITileSchema schema)
    {
        int n = 0;
        long bytes = 0;
        foreach (var k in Kacheln(schema)) { n++; bytes += Kachelgroesse.JeKachel(k.Index.Level); }
        return (n, bytes);
    }

    private IEnumerable<TileInfo> Alle(ITileSchema schema)
    {
        if (Weg != null)
            return Streifen.Kacheln(Punkte(), Km, MinZoom, MaxZoom)
                .Select(k => new TileInfo { Index = new TileIndex(k.x, k.y, k.z) });
        var box = OfflineManager.MercatorBox(MinLon, MinLat, MaxLon, MaxLat);
        var bereich = new Extent(box.MinX, box.MinY, box.MaxX, box.MaxY);
        return Enumerable.Range(MinZoom, MaxZoom - MinZoom + 1).SelectMany(z => schema.GetTileInfos(bereich, z));
    }

    public bool Enthaelt(double lat, double lon) =>
        lat >= MinLat && lat <= MaxLat && lon >= MinLon && lon <= MaxLon
        && (Weg == null || Punkte().Any(p => NavGeo.Haversine(lat, lon, p.lat, p.lon) <= Km * 1000));

    private List<(double lat, double lon)> Punkte() => Weg!.Select(p => (p[0], p[1])).ToList();

    /// <summary>Können sich beide Gebiete Kacheln teilen? Großzügig, weil Kacheln der Stufe 10 (0,35°) überstehen.</summary>
    public bool Beruehrt(OfflineGebiet g)
    {
        const double rand = 0.4;
        return g.MinLon <= MaxLon + rand && g.MaxLon >= MinLon - rand
            && g.MinLat <= MaxLat + rand && g.MaxLat >= MinLat - rand;
    }
}
