using System.Net.Http;
using System.Text.Json;

namespace WalkHop;

/// <summary>Eine vordefinierte Offline-Region des Servers (/navi/karten.json). Die bbox
/// (min_lon, min_lat, max_lon, max_lat) nutzt die App, um die Raster-Kacheln dieser Region
/// vorzuladen. (Die Server-PMTiles selbst sind für die Web-Offline-Karte; die App lädt Raster.)
/// MaxZoom (max_zoom vom Server) gilt nur noch für Downloads älterer App-Versionen; heute wählt der Nutzer aus Stufen.
/// Routing: Straßennetz und Ortsliste für die Navigation ohne Internet, null = gibt es dort nicht.</summary>
public record KartenRegion(string Id, string Name, string Gruppe,
                           double MinLon, double MinLat, double MaxLon, double MaxLat,
                           int MaxZoom = KartenRegion.StandardMaxZoom, RoutingPaket? Routing = null)
{
    public const int StandardMaxZoom = 14;
    public const int HoechsterMaxZoom = 16;   // Obergrenze, falls der Server Unsinn liefert

    /// <summary>Zoomstufen zur Auswahl beim Herunterladen, in jeder Region beide (Edgar, 28.12.2026).
    /// Gezählt am 28.12.2026: Stufe 15 hat 3.190 (Lanzarote) bis 73.289 Kacheln (Niedersachsen Nordwest).
    /// OpenTopoMap bittet, den Server nicht mit Massendownloads zu belasten (opentopomap.org/about): Die App
    /// lädt darum weiter eine Kachel nach der anderen.</summary>
    public IReadOnlyList<int> Stufen { get; } = new[] { StandardMaxZoom, FeineStufe };

    public const int FeineStufe = 15;

    public double MitteLat => (MinLat + MaxLat) / 2;
    public double MitteLon => (MinLon + MaxLon) / 2;
}

/// <summary>Lädt die Liste der vordefinierten Offline-Regionen vom Server.</summary>
public static class RegionenService
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private static readonly Sicherung _sicherung = new(Path.Combine(FileSystem.AppDataDirectory, "regionen.json"));

    /// <summary>Hat der letzte Abruf eine Antwort (oder ihre Kopie) bekommen? Unterscheidet eine leere Liste
    /// vom fehlenden Netz.</summary>
    public static bool Erreicht { get; private set; }

    public static async Task<List<KartenRegion>> LadeAsync()
    {
        Erreicht = false;
        try
        {
            var (roh, ausKopie) = await _sicherung.HolenAsync(_http, AppConfig.ApiBase + "/navi/karten.json");
            Erreicht = true;
            var regionen = ParseRegionen(roh);   // Parsen separat → unit-testbar
            if (!ausKopie && regionen.Count > 0) _sicherung.Merken(roh);
            return regionen;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); Meldung.Nebenbei("Regionen laden", ex); return new List<KartenRegion>(); }
    }

    /// <summary>Parst die Regionen aus dem rohen JSON-String (separat von der HTTP-Methode,
    /// damit unit-testbar – analog zu TourService.ParseTouren / FotoService.ParseFotos). Defensiv:
    /// fehlende/falsch typisierte bbox-Werte werden übersprungen statt zu crashen.</summary>
    public static List<KartenRegion> ParseRegionen(string roh)
    {
        var liste = new List<KartenRegion>();
        JsonDocument doc;
        try { doc = JsonDocument.Parse(roh); }
        catch (JsonException) { return liste; }
        using (doc)
        {
            if (!doc.RootElement.TryGetProperty("regionen", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return liste;
            foreach (var r in arr.EnumerateArray())
            {
                if (!r.TryGetProperty("bbox", out var bb) || bb.ValueKind != JsonValueKind.Array || bb.GetArrayLength() < 4)
                    continue;
                // Alle vier bbox-Werte müssen Zahlen sein, sonst Eintrag überspringen (kein Crash bei GetDouble).
                if (bb[0].ValueKind != JsonValueKind.Number || bb[1].ValueKind != JsonValueKind.Number
                    || bb[2].ValueKind != JsonValueKind.Number || bb[3].ValueKind != JsonValueKind.Number)
                    continue;
                liste.Add(new KartenRegion(
                    Str(r, "id"), Str(r, "name"), Str(r, "gruppe"),
                    bb[0].GetDouble(), bb[1].GetDouble(), bb[2].GetDouble(), bb[3].GetDouble(),
                    MaxZoom(r), RoutingPaket.Parse(r)));
            }
        }
        return liste;
    }

    // Fehlt max_zoom (älterer Server) oder ist es keine ganze Zahl, gilt der Standard.
    private static int MaxZoom(JsonElement e) =>
        e.TryGetProperty("max_zoom", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int z)
            ? Math.Clamp(z, KartenRegion.StandardMaxZoom, KartenRegion.HoechsterMaxZoom)
            : KartenRegion.StandardMaxZoom;

    private static string Str(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
