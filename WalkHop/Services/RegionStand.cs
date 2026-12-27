using BruTile;
using BruTile.Cache;
using BruTile.Web;

namespace WalkHop;

/// <summary>Was von einer Region schon auf dem Gerät liegt. Gezählt werden die Kacheldateien selbst, nicht der
/// Paket-Index: Der kennt einen Download nicht, der mit der App beendet wurde (Edgar, 27.12.2026).</summary>
public record RegionStand(int Geladen, int Gesamt, bool NetzFehlt)
{
    // Einzelne Kacheln gibt es beim Kartendienst nicht; ab diesem Anteil gilt die Karte als vollständig.
    public const double VollstaendigAb = 0.95;

    public bool KarteVollstaendig => Gesamt > 0 && Geladen >= Gesamt * VollstaendigAb;
    public bool Vollstaendig => KarteVollstaendig && !NetzFehlt;

    public static RegionStand Pruefen(KartenRegion r, HttpTileSource quelle)
    {
        bool netzFehlt = OfflineManager.Netz(r) is { } netz && !RoutingSpeicher.Aktuell(r, netz);
        if (quelle.PersistentCache is not FileCache cache) return new RegionStand(0, 0, netzFehlt);

        var box = OfflineManager.MercatorBox(r.MinLon, r.MinLat, r.MaxLon, r.MaxLat);
        var bereich = new Extent(box.MinX, box.MinY, box.MaxX, box.MaxY);
        int geladen = 0, gesamt = 0;
        for (int z = OfflineManager.RegionMinZoom; z <= r.MaxZoom && gesamt < OfflineManager.MaxKachelnRegion; z++)
            foreach (var info in quelle.Schema.GetTileInfos(bereich, z))
            {
                if (File.Exists(cache.GetFileName(info.Index))) geladen++;
                if (++gesamt >= OfflineManager.MaxKachelnRegion) break;
            }
        return new RegionStand(geladen, gesamt, netzFehlt);
    }
}
