using BruTile.Cache;
using BruTile.Web;
using Microsoft.Maui.Storage;

namespace WalkHop;

/// <summary>
/// Offline-Karten: Angeschaute Kacheln landen automatisch auf der Platte und sind ohne Internet verfügbar.
/// „Herunterladen“ holt zusätzlich ein ganzes Gebiet vorab.
/// </summary>
public static class OfflineKarte
{
    public static string CacheDir { get; } =
        Path.Combine(FileSystem.AppDataDirectory, "kartencache");

    /// <summary>Kartenbilder, die von diesem Tag noch frei sind (<see cref="Kachelgrenze"/>).</summary>
    private static readonly Kachelgrenze _grenze = new(
        () => Preferences.Get("kacheln_heute", ""), s => Preferences.Set("kacheln_heute", s), () => DateTime.Now);

    /// <summary>Lädt alle Kacheln des Gebiets auf das Handy. Was schon da ist, wird nicht noch einmal geholt.</summary>
    /// <returns>Da = Kacheln des Gebiets, die jetzt auf dem Handy liegen; Grenze = Rest erst morgen.</returns>
    public static async Task<(int Da, bool Grenze)> DownloadAsync(HttpTileSource quelle, OfflineGebiet gebiet,
        IProgress<(int done, int total)>? prog = null)
    {
        var cache = quelle.PersistentCache as FileCache;
        var infos = gebiet.Kacheln(quelle.Schema).ToList();
        int done = 0, da = 0, fehler = 0;
        bool grenze = false;
        foreach (var info in infos)
        {
            try
            {
                if (cache != null && File.Exists(cache.GetFileName(info.Index))) da++;
                else if (_grenze.Erreicht) grenze = true;   // weiterzählen, was schon da ist
                else
                {
                    await quelle.GetTileAsync(info);
                    _grenze.Zaehlen();
                    da++;
                }
            }
            catch (Exception ex)
            {
                if (fehler++ == 0) Meldung.Notiz("KACHELN", $"z{info.Index.Level}: {ex.Message}");
            }
            prog?.Report((++done, infos.Count));
        }
        if (fehler > 0 || grenze)
            Meldung.Notiz("KACHELN", $"{da} von {infos.Count} da, {fehler} fehlgeschlagen, Tagesgrenze erreicht={grenze}");
        return (da, grenze);
    }

    // ---- Schätzung (für die Anzeige VOR dem Download), Bytes je Kachel: Kachelgroesse ----
    private static int XKachel(double lon, int z) =>
        (int)Math.Floor((lon + 180.0) / 360.0 * (1L << z));

    private static int YKachel(double lat, int z)
    {
        double r = lat * Math.PI / 180.0;
        double y = (1 - Math.Log(Math.Tan(r) + 1.0 / Math.Cos(r)) / Math.PI) / 2.0 * (1L << z);
        return (int)Math.Floor(y);
    }

    /// <summary>Anzahl OSM-Kacheln für eine Geo-bbox über die Zoomstufen minZoom..maxZoom
    /// (für die Größen-Schätzung vor dem Laden). Bricht bei <paramref name="deckel"/> ab.</summary>
    public static int KachelAnzahl(double minLon, double minLat, double maxLon, double maxLat,
        int minZoom, int maxZoom, int deckel = int.MaxValue)
    {
        long summe = 0;
        for (int z = minZoom; z <= maxZoom; z++)
        {
            int x0 = XKachel(minLon, z), x1 = XKachel(maxLon, z);
            int y0 = YKachel(maxLat, z), y1 = YKachel(minLat, z);   // maxLat = oben (kleineres y)
            long nx = Math.Max(0, x1 - x0 + 1), ny = Math.Max(0, y1 - y0 + 1);
            summe += nx * ny;
            if (summe >= deckel) return deckel;
        }
        return (int)Math.Min(summe, int.MaxValue);
    }
}
