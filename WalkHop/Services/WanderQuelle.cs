using BruTile;
using BruTile.Web;

namespace WalkHop;

/// <summary>Karte „Wandern“: zuerst die geladenen Kartendateien, für den Rest OpenTopoMap (mit Ablage auf dem Gerät).</summary>
public sealed class WanderQuelle(HttpTileSource netz) : ITileSource
{
    public ITileSchema Schema => netz.Schema;
    public string Name => netz.Name;
    public Attribution Attribution => netz.Attribution;

    public async Task<byte[]?> GetTileAsync(TileInfo t) =>
        await Task.Run(() => AusDatei(t.Index)) ?? await netz.GetTileAsync(t);

    private static byte[]? AusDatei(TileIndex i)
    {
        try { return KartenArchiv.Kachel(i.Level, i.Col, i.Row); }
        catch (Exception ex) { Meldung.Notiz("KARTENDATEI", $"z{i.Level}: {ex.Message}"); return null; }
    }
}
