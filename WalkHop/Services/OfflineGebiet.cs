using BruTile;

namespace WalkHop;

/// <summary>Ausschnitt und Zoomstufen einer Offline-Karte: genau die Kacheln, die ihr Download holt.</summary>
public record OfflineGebiet(double MinLon, double MinLat, double MaxLon, double MaxLat,
                            int MinZoom, int MaxZoom, int MaxKacheln)
{
    public static OfflineGebiet Von(KartenRegion r, int stufe) => new(r.MinLon, r.MinLat, r.MaxLon, r.MaxLat,
        OfflineManager.RegionMinZoom, stufe, OfflineManager.MaxKachelnRegion);

    /// <summary>Kacheln in derselben Reihenfolge und mit demselben Deckel wie <see cref="OfflineKarte.DownloadAsync"/>.</summary>
    public IEnumerable<TileInfo> Kacheln(ITileSchema schema)
    {
        var box = OfflineManager.MercatorBox(MinLon, MinLat, MaxLon, MaxLat);
        var bereich = new Extent(box.MinX, box.MinY, box.MaxX, box.MaxY);
        int n = 0;
        for (int z = MinZoom; z <= MaxZoom; z++)
            foreach (var info in schema.GetTileInfos(bereich, z))
            {
                if (n++ >= MaxKacheln) yield break;
                yield return info;
            }
    }

    public bool Enthaelt(double lat, double lon) =>
        lat >= MinLat && lat <= MaxLat && lon >= MinLon && lon <= MaxLon;

    /// <summary>Können sich beide Gebiete Kacheln teilen? Großzügig, weil Kacheln der Stufe 10 (0,35°) überstehen.</summary>
    public bool Beruehrt(OfflineGebiet g)
    {
        const double rand = 0.4;
        return g.MinLon <= MaxLon + rand && g.MaxLon >= MinLon - rand
            && g.MinLat <= MaxLat + rand && g.MaxLat >= MinLat - rand;
    }
}
