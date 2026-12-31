using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace WalkHop;

/// <summary>Eine Route, die auf dem Server liegt. <paramref name="Tag"/> ist null bei Wegen, die ältere App-Fassungen und die
/// Webseite dort abgelegt haben; sie haben nur einen Zeitpunkt.</summary>
public sealed record ServerRoute(long Id, DateOnly? Tag, DateTimeOffset Zeitpunkt, string Name, string Ort, double Meter, int GehzeitS);

/// <summary>Aufrufe für die Routen im Konto (Server: core/routen_views.py). Nie werfend; Fehler stehen im Protokoll.
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public sealed class RoutenDienst
{
    public const int MaxPunkte = 20_000;   // wie MAX_PUNKTE auf dem Server

    private readonly HttpClient _http;
    private readonly string _basis;
    private readonly Func<string?> _token;

    public RoutenDienst(string basis, Func<string?> token, HttpMessageHandler? handler = null)
    {
        _basis = basis;
        _token = token;
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    /// <summary>Alle Routen des Kontos ohne ihre Punkte; null, wenn der Server nicht antwortet.</summary>
    public async Task<List<ServerRoute>?> ListeAsync()
    {
        if (await RufeAsync(HttpMethod.Get, "routen.json") is not { } text) return null;
        return Lesen("Liste", text, w => w.GetProperty("routen").EnumerateArray().Select(Eine).ToList());
    }

    /// <summary>Die Punkte einer Route; null, wenn der Server nicht antwortet oder sie nicht kennt.</summary>
    public async Task<List<SpurPunkt>?> PunkteAsync(ServerRoute route)
    {
        if (await RufeAsync(HttpMethod.Get, Pfad(route)) is not { } text) return null;
        return Lesen("Route", text, w => w.GetProperty("punkte").EnumerateArray().Select(Punkt).ToList());
    }

    /// <summary>Legt die Route eines Tages ab und ersetzt eine vorhandene.</summary>
    public async Task<bool> SendenAsync(DateOnly tag, RoutenEintrag eintrag, IReadOnlyList<SpurPunkt> punkte)
    {
        int jeder = (punkte.Count + MaxPunkte - 1) / MaxPunkte;   // 1, solange alle passen
        return await RufeAsync(HttpMethod.Put, Pfad(tag), new
        {
            name = eintrag.Name ?? "", ort = eintrag.Ort ?? "",
            meter = (int)Math.Round(eintrag.Meter), dauer_s = eintrag.GehzeitS,
            punkte = punkte.Where((p, i) => i % Math.Max(jeder, 1) == 0 || p.NachFahrt).Take(MaxPunkte).Select(Feld).ToArray(),
        }) != null;
    }

    /// <summary>True auch, wenn dort nichts lag.</summary>
    public async Task<bool> LoeschenAsync(DateOnly tag) => await RufeAsync(HttpMethod.Delete, Pfad(tag)) != null;

    public async Task<bool> LoeschenAsync(ServerRoute route) => await RufeAsync(HttpMethod.Delete, Pfad(route)) != null;

    /// <summary>Löscht alle Tagesrouten des Kontos. Ältere Wege ohne Tag bleiben; sie stehen einzeln in der Liste.</summary>
    public async Task<bool> AllesLoeschenAsync() => await RufeAsync(HttpMethod.Delete, "routen.json") != null;

    private static string Pfad(DateOnly tag) => $"routen/{RoutenOrdner.TagText(tag)}.json";

    private static string Pfad(ServerRoute r)
        => r.Tag is { } tag ? Pfad(tag) : string.Create(CultureInfo.InvariantCulture, $"routen/alt/{r.Id}.json");

    private static double[] Feld(SpurPunkt p) => p.NachFahrt ? [p.Zeit, p.Lat, p.Lon, 1] : [p.Zeit, p.Lat, p.Lon];

    private static SpurPunkt Punkt(JsonElement e)
        => new((long)e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble(), e.GetArrayLength() > 3);

    private static ServerRoute Eine(JsonElement e) => new(
        e.GetProperty("id").GetInt64(),
        e.GetProperty("tag").GetString() is { } tag ? DateOnly.ParseExact(tag, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        e.GetProperty("zeitpunkt").GetDateTimeOffset(),
        e.GetProperty("name").GetString() ?? "", e.GetProperty("ort").GetString() ?? "",
        e.GetProperty("meter").GetDouble(), e.GetProperty("dauer_s").GetInt32());

    private static T? Lesen<T>(string was, string text, Func<JsonElement, T> auswerten) where T : class
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return auswerten(doc.RootElement);
        }
        catch (Exception ex) { Meldung.Notiz("ROUTEN", $"{was} unlesbar: {ex.GetType().Name} {ex.Message}"); return null; }
    }

    // Antworttext bei Erfolg, sonst null.
    private async Task<string?> RufeAsync(HttpMethod art, string pfad, object? daten = null)
    {
        if (_token() is not { Length: > 0 } token) return null;
        try
        {
            using var anfrage = new HttpRequestMessage(art, $"{_basis}/navi/{pfad}");
            anfrage.Headers.Authorization = new AuthenticationHeaderValue("Token", token);
            if (daten != null) anfrage.Content = new StringContent(JsonSerializer.Serialize(daten), Encoding.UTF8, "application/json");
            using var antwort = await _http.SendAsync(anfrage);
            if (antwort.IsSuccessStatusCode) return await antwort.Content.ReadAsStringAsync();
            if (art == HttpMethod.Delete && antwort.StatusCode == HttpStatusCode.NotFound) return "";
            Meldung.Notiz("ROUTEN", $"{art} {pfad}: {(int)antwort.StatusCode}");
        }
        catch (Exception ex) { Meldung.Notiz("ROUTEN", $"{art} {pfad}: {ex.GetType().Name} {ex.Message}"); }
        return null;
    }
}
