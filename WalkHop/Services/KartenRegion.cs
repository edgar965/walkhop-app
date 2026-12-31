using System.Text.Json;

namespace WalkHop;

/// <summary>Eine vordefinierte Offline-Region des Servers (/navi/karten.json). Die bbox
/// (min_lon, min_lat, max_lon, max_lat) nutzt die App, um die Raster-Kacheln dieser Region
/// vorzuladen. (Die Server-PMTiles selbst sind für die Web-Offline-Karte; die App lädt Raster.)
/// Gibt es fertige Dateien (<see cref="Karte"/>), lädt die App diese statt einzelner Kacheln.
/// MaxZoom (max_zoom vom Server) gilt nur noch für Downloads älterer App-Versionen; heute wählt der Nutzer aus Stufen.
/// Routing: Straßennetz und Ortsliste für die Navigation ohne Internet, null = gibt es dort nicht.</summary>
public record KartenRegion(string Id, string Name, string Gruppe,
                           double MinLon, double MinLat, double MaxLon, double MaxLat,
                           int MaxZoom = KartenRegion.StandardMaxZoom, RoutingPaket? Routing = null)
{
    public const int StandardMaxZoom = 14;
    public const int FeineStufe = 15;
    private const int KleinsteStufe = 11, HoechsterMaxZoom = 16;   // Grenzen, falls der Server Unsinn liefert

    private static readonly int[] _standard = { StandardMaxZoom, FeineStufe };

    /// <summary>Zoomstufen zur Auswahl beim Herunterladen, aufsteigend und nie leer: 14 und 15 in jeder Region
    /// (Edgar, 28.12.2026), ganze Länder gröber (Feld „stufen“ vom Server, core/karten_laender.py; Edgar, 31.12.2026).
    /// Gezählt am 28.12.2026: Stufe 15 hat 3.190 (Lanzarote) bis 73.289 Kacheln (Niedersachsen Nordwest).
    /// OpenTopoMap bittet, den Server nicht mit Massendownloads zu belasten (opentopomap.org/about): Die App
    /// lädt darum weiter eine Kachel nach der anderen.</summary>
    public IReadOnlyList<int> Stufen { get; init; } = _standard;

    /// <summary>Fertige Dateien der Region; ihre Stufen sind dann die zur Auswahl. null = einzelne Kacheln.</summary>
    public RegionsKarte? Karte { get; init; }

    /// <summary>Ganzes Land (Feld „laender“ vom Server). Steht in der Liste hinter den Regionen, siehe
    /// <see cref="Regionenfolge"/>.</summary>
    public bool IstLand { get; init; }

    public double MitteLat => (MinLat + MaxLat) / 2;
    public double MitteLon => (MinLon + MaxLon) / 2;

    /// <summary>null, wenn die bbox fehlt oder nicht aus vier Zahlen besteht (kein Absturz bei GetDouble).</summary>
    public static KartenRegion? Parse(JsonElement r)
    {
        if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("bbox", out var bb)
            || bb.ValueKind != JsonValueKind.Array || bb.GetArrayLength() < 4
            || bb.EnumerateArray().Take(4).Any(z => z.ValueKind != JsonValueKind.Number))
            return null;
        var karte = RegionsKarte.Parse(r);
        return new KartenRegion(Str(r, "id"), Str(r, "name"), Str(r, "gruppe"),
            bb[0].GetDouble(), bb[1].GetDouble(), bb[2].GetDouble(), bb[3].GetDouble(),
            LiesMaxZoom(r), RoutingPaket.Parse(r)) { Karte = karte, Stufen = karte?.Stufen ?? LiesStufen(r) };
    }

    // Fehlt max_zoom (älterer Server) oder ist es keine ganze Zahl, gilt der Standard.
    private static int LiesMaxZoom(JsonElement e) =>
        e.TryGetProperty("max_zoom", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int z)
            ? Math.Clamp(z, StandardMaxZoom, HoechsterMaxZoom)
            : StandardMaxZoom;

    private static int[] LiesStufen(JsonElement e)
    {
        if (!e.TryGetProperty("stufen", out var v) || v.ValueKind != JsonValueKind.Array) return _standard;
        var stufen = v.EnumerateArray()
            .Select(s => s.ValueKind == JsonValueKind.Number && s.TryGetInt32(out int z) ? z : 0)
            .Where(z => z is >= KleinsteStufe and <= HoechsterMaxZoom).Distinct().Order().ToArray();
        return stufen.Length > 0 ? stufen : _standard;
    }

    private static string Str(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
