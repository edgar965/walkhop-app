using System.Net.Http;
using System.Text.Json;

namespace WalkHop;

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
            var regionen = ParseRegionen(roh);
            if (!ausKopie && regionen.Count > 0) _sicherung.Merken(roh);
            return regionen;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); Meldung.Nebenbei("Regionen laden", ex); return new List<KartenRegion>(); }
    }

    /// <summary>Regionen und ganze Länder („laender“, gröbere Stufen) aus dem rohen JSON-String. Defensiv:
    /// unbrauchbare Einträge überspringt <see cref="KartenRegion.Parse"/>, statt zu crashen.</summary>
    public static List<KartenRegion> ParseRegionen(string roh)
    {
        var liste = new List<KartenRegion>();
        JsonDocument doc;
        try { doc = JsonDocument.Parse(roh); }
        catch (JsonException) { return liste; }
        using (doc)
        {
            foreach (var feld in new[] { "regionen", "laender" })
                if (doc.RootElement.TryGetProperty(feld, out var arr) && arr.ValueKind == JsonValueKind.Array)
                    liste.AddRange(arr.EnumerateArray().Select(KartenRegion.Parse).OfType<KartenRegion>()
                        .Select(r => r with { IstLand = feld == "laender" }));
        }
        return liste;
    }
}
