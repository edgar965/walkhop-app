using BruTile;
using BruTile.Cache;
using BruTile.Predefined;
using BruTile.Web;

namespace WalkHop;

/// <summary>Die Kartenarten plus das Wander-/Radwege-Overlay. Jede Quelle legt ihre Bilder in einem eigenen
/// Unterordner von <see cref="OfflineKarte.CacheDir"/> ab.
/// Eine vierte Art „Dunkel“ (CARTO) gab es bis 31.12.2026. Sie ist weg, weil CARTO die Bilder ohne Vertrag nur für
/// nicht gewerbliche Zwecke freigibt. Nachts dunkelt <see cref="EuropaKarte"/> die gewählte Karte ab.</summary>
public enum Kartenmodus { Wandern, Standard, Satellit }

public static class MapQuellen
{
    internal const string UA = "Spin1More/1.0 (+https://spin1more.com)";

    private static FileCache Cache(string sub)
    {
        var d = Path.Combine(OfflineKarte.CacheDir, sub);
        Directory.CreateDirectory(d);
        return new FileCache(d, "png");
    }

    /// <summary>Karte abdunkeln? „nacht“ immer, „tag“ nie, „auto“ nach dem Handy.</summary>
    public static bool Nacht(string farbmodus, bool systemDunkel) =>
        farbmodus == "nacht" || (farbmodus == "auto" && systemDunkel);

    public static HttpTileSource Quelle(Kartenmodus m) => m switch
    {
        Kartenmodus.Standard => Bauen("standard",
            "https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", new[] { "a", "b", "c" }, 19),
        Kartenmodus.Satellit => SatellitQuelle.Neu(),
        _ => Bauen("wandern",
            "https://{s}.tile.opentopomap.org/{z}/{x}/{y}.png", new[] { "a", "b", "c" }, 17),
    };

    /// <summary>Woraus Offline-Karten geladen werden: immer „Wandern“. OpenStreetMap („Standard“) verbietet das
    /// Speichern ganzer Gebiete, Mapbox („Satellit“) lässt Bilder nur 12 Stunden aufheben.</summary>
    public static HttpTileSource Offline => Quelle(Kartenmodus.Wandern);

    /// <summary>Wanderwege- (Fuß) bzw. Radwege-Overlay (waymarkedtrails).</summary>
    public static HttpTileSource Wanderwege(bool rad) => Bauen(
        rad ? "radwege" : "wanderwege",
        $"https://tile.waymarkedtrails.org/{(rad ? "cycling" : "hiking")}/{{z}}/{{x}}/{{y}}.png", null, 18);

    private static HttpTileSource Bauen(string name, string url, string[]? nodes, int maxZoom)
    {
        var schema = new GlobalSphericalMercator(YAxis.OSM, 0, maxZoom, name);
        return new HttpTileSource(schema, url, nodes, name: name,
            persistentCache: Cache(name), userAgent: UA);
    }
}
