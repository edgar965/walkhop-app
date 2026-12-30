using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace WalkHop;

/// <summary>Eine Live-Position eines Gruppenmitglieds (vom Server /navi/gruppe/&lt;code&gt;.json).</summary>
public record GruppenMitglied(string Name, double Lat, double Lng, int AlterS);

/// <summary>Live-Positions-Sharing in einer Gruppe (per Code), zustandslos über den Server-Cache.
/// POST /navi/gruppe/position teilt die eigene Position; GET /navi/gruppe/&lt;code&gt;.json liefert
/// die Mitglieder. Beide Endpunkte sind öffentlich (kein Login nötig) und IP-gedrosselt.</summary>
public static class GruppeService
{
    // Timeout bewusst KLEINER als das 5-s-Poll-Intervall (4 s): so bricht eine hängende
    // Anfrage VOR dem nächsten Tick ab, statt dass sich überlappende Anfragen stauen.
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };

    // Der Server führt Mitglieder nach Namen: Nach dem Umbenennen steht der alte Name dort noch eine Weile.
    private static readonly HashSet<string> _eigeneNamen = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>True, wenn dieses Gerät seit dem App-Start unter dem Namen gesendet hat.</summary>
    public static bool BinIch(string name) => _eigeneNamen.Contains(name);

    /// <summary>Teilt die eigene Position in der Gruppe (POST). True bei Erfolg.</summary>
    public static async Task<bool> SendePositionAsync(string code, string name, double lat, double lng)
    {
        code = GruppenCode.Saeubern(code);
        if (code.Length == 0) return false;
        _eigeneNamen.Add(name);
        try
        {
            var body = JsonSerializer.Serialize(new { gruppe = code, name, lat, lng });
            using var req = new HttpRequestMessage(HttpMethod.Post, AppConfig.ApiBase + "/navi/gruppe/position")
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (Auth.Token is { } tok) req.Headers.Add("Authorization", "Token " + tok);
            using var resp = await _http.SendAsync(req);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); Meldung.Nebenbei("Position in Gruppe teilen", ex); return false; }
    }

    private static string NameAdresse(string code)
        => AppConfig.ApiBase + $"/navi/gruppe/{GruppenCode.Saeubern(code)}/name.json";

    /// <summary>Gewählter Name der Gruppe; "" = keiner gesetzt, null = Server nicht erreichbar.</summary>
    public static async Task<string?> NameHolenAsync(string code)
    {
        try { return NameAus(await _http.GetStringAsync(NameAdresse(code))); }
        catch (Exception ex) { Meldung.Notiz("GRUPPE", "Gruppenname nicht geladen: " + ex.GetType().Name); return null; }
    }

    /// <summary>Setzt den Namen für alle in der Gruppe. Liefert ihn, wie der Server ihn gespeichert hat; null = nicht gespeichert.</summary>
    public static async Task<string?> NameSetzenAsync(string code, string name)
    {
        try
        {
            using var inhalt = new StringContent(JsonSerializer.Serialize(new { name }), Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync(NameAdresse(code), inhalt);
            resp.EnsureSuccessStatusCode();
            return NameAus(await resp.Content.ReadAsStringAsync());
        }
        catch (Exception ex) { Meldung.Notiz("GRUPPE", "Gruppenname nicht gespeichert: " + ex.GetType().Name); return null; }
    }

    private static string NameAus(string roh)
    {
        using var doc = JsonDocument.Parse(roh);
        return doc.RootElement.GetProperty("name").GetString() ?? "";
    }

    /// <summary>Holt die aktuellen Mitglieder-Positionen der Gruppe (GET). Leere Liste bei Fehler.</summary>
    public static async Task<List<GruppenMitglied>> HoleAsync(string code)
    {
        var liste = new List<GruppenMitglied>();
        code = GruppenCode.Saeubern(code);
        if (code.Length == 0) return liste;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, AppConfig.ApiBase + $"/navi/gruppe/{code}.json");
            if (Auth.Token is { } tok) req.Headers.Add("Authorization", "Token " + tok);
            using var resp = await _http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return liste;
            var roh = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(roh);
            if (!doc.RootElement.TryGetProperty("mitglieder", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return liste;
            foreach (var m in arr.EnumerateArray())
            {
                if (!m.TryGetProperty("lat", out var la) || la.ValueKind != JsonValueKind.Number) continue;
                if (!m.TryGetProperty("lng", out var ln) || ln.ValueKind != JsonValueKind.Number) continue;
                string name = m.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
                int alter = m.TryGetProperty("alter_s", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetInt32() : 0;
                liste.Add(new GruppenMitglied(name, la.GetDouble(), ln.GetDouble(), alter));
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); Meldung.Nebenbei("Gruppenmitglieder laden", ex); }
        return liste;
    }
}
