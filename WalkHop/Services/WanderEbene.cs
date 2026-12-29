using BruTile;
using BruTile.Cache;
using Mapsui;
using Mapsui.Tiling.Layers;
using Mapsui.Tiling.Rendering;

namespace WalkHop;

/// <summary>Zusatzebene Wander- bzw. Radwege (waymarkedtrails) für die Navigationskarte.
///
/// Fehlt eine Kachel, nimmt Mapsui die nächstgröbere und vergrößert sie, beliebig weit. Bei der Grundkarte ist das
/// erwünscht, hier verdeckt es sie. Gemessen am 29.12.2026: Linien im Original 4–5 Punkte breit, auf Edgars Foto
/// (Build 43, schwacher Empfang) 50, also rund zehnfach. Die Ebene gehört nicht zum Offline-Paket, darum
/// trifft es sie ohne Netz zuerst. Gröber als <see cref="MaxGroeber"/> Stufen wird sie weggelassen.</summary>
internal sealed class WanderEbene : IRenderFetchStrategy
{
    private const int MaxGroeber = 1;   // höchstens doppelt so breit wie im Original

    public static TileLayer Neu() => new(MapQuellen.Wanderwege(Einst.Profil == "bicycle"),
        renderFetchStrategy: new WanderEbene())
    { Name = "Wanderwege", Enabled = Einst.Wanderwege };

    public IList<IFeature> Get(MRect extent, double resolution, ITileSchema schema, ITileCache<IFeature?> memoryCache)
    {
        int stufe = BruTile.Utilities.GetNearestLevel(schema.Resolutions, resolution);
        var kacheln = new Dictionary<TileIndex, IFeature>();
        RenderFetchStrategy.GetRecursive(kacheln, schema, memoryCache,
            new Extent(extent.MinX, extent.MinY, extent.MaxX, extent.MaxY), stufe);
        return kacheln.Where(k => k.Key.Level >= stufe - MaxGroeber)
                      .OrderBy(k => k.Key.Level)   // grobe zuerst, feine darüber
                      .Select(k => k.Value).ToList();
    }
}
