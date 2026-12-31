using System.Net;
using System.Net.Http;
using System.Text.Json;
using BruTile;
using BruTile.Cache;
using BruTile.Predefined;
using BruTile.Web;

namespace WalkHop;

/// <summary>Satellitenbilder von Mapbox, dieselben wie im Browser (djangoCode/static/js/helpers/satellit.js).
/// Der öffentliche Schlüssel steht nicht in der App: Der Server liefert ihn unter /navi/satellit.json, er lässt sich
/// also ohne neue App-Fassung tauschen.
/// Kacheln mit 512 Punkten, eine Stufe niedriger angefragt: gleiche Schärfe wie 256er, aber ein Viertel der Abrufe.
/// Mapbox zählt je Kachel; ohne Zahlungsmittel sind 20.000 im Monat frei (Mapbox-Konsole, 31.12.2026), danach
/// antwortet Mapbox mit einem Fehler und es bleibt die grobe <see cref="EuropaKarte"/> stehen.
/// Bis 31.12.2026 kamen die Bilder von Esri; ohne Konto und Schlüssel war das nicht erlaubt.</summary>
public static class SatellitQuelle
{
    private const int Pixel = 512;
    private const string Kacheln = "https://api.mapbox.com/styles/v1/mapbox/satellite-v9/tiles/512/{z}/{x}/{y}";

    /// <summary>So lange erlaubt Mapbox das Aufheben (Cache-Control: max-age=43200, gemessen 31.12.2026).</summary>
    private static readonly TimeSpan Haltbar = TimeSpan.FromHours(12);

    /// <summary>Pause nach einem Fehlschlag, damit nicht jede Kachel einzeln nach dem Schlüssel fragt.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(15);

    private static readonly HttpClient _http = NeuerClient();
    private static readonly SemaphoreSlim _einer = new(1, 1);
    private static string? _schluessel;
    private static DateTime _nichtVor = DateTime.MinValue;

    private static string Ablage => Path.Combine(OfflineKarte.CacheDir, "satellit_mapbox");
    private static string AblageEsri => Path.Combine(OfflineKarte.CacheDir, "satellit");

    public static HttpTileSource Neu()
    {
        Directory.CreateDirectory(Ablage);
        return new HttpTileSource(Schema(), Kacheln, name: "satellit",
            persistentCache: new FileCache(Ablage, "jpg", Haltbar), tileFetcher: HolenAsync);
    }

    /// <summary>Löscht die alten Esri-Bilder und abgelaufene Mapbox-Bilder; beides zeigt die App nicht mehr.</summary>
    public static void Aufraeumen()
    {
        try
        {
            if (Directory.Exists(AblageEsri)) Directory.Delete(AblageEsri, recursive: true);
            if (!Directory.Exists(Ablage)) return;
            var grenze = DateTime.Now - Haltbar;
            foreach (var datei in Directory.EnumerateFiles(Ablage, "*.jpg", SearchOption.AllDirectories))
                if (File.GetLastWriteTime(datei) < grenze) File.Delete(datei);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Meldung.Nebenbei("Satellitenbilder aufräumen", ex);
        }
    }

    /// <summary>Den Schlüssel aus der Serverantwort lesen; null, wenn keiner darin steht.</summary>
    public static string? SchluesselAus(string roh)
    {
        try
        {
            using var doc = JsonDocument.Parse(roh);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("schluessel", out var s) && s.ValueKind == JsonValueKind.String
                   && !string.IsNullOrWhiteSpace(s.GetString()) ? s.GetString()!.Trim() : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Dieselben Auflösungen wie 256er-Kacheln der Stufen 1 bis 19, als 512er der Stufen 0 bis 18.</summary>
    public static TileSchema Schema()
    {
        var klein = new GlobalSphericalMercator(YAxis.OSM, 1, 19, "satellit");
        var schema = new TileSchema
        {
            Name = klein.Name, Srs = klein.Srs, Extent = klein.Extent, YAxis = klein.YAxis,
            OriginX = klein.OriginX, OriginY = klein.OriginY, Format = "jpg",
        };
        foreach (var r in klein.Resolutions.Values)
            schema.Resolutions[r.Level - 1] = new Resolution(r.Level - 1, r.UnitsPerPixel, Pixel, Pixel);
        return schema;
    }

    private static async Task<byte[]> HolenAsync(Uri adresse)
    {
        var schluessel = await SchluesselAsync();
        using var antwort = await _http.GetAsync($"{adresse}?access_token={Uri.EscapeDataString(schluessel)}");
        if (antwort.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            // Getauscht oder gesperrt: beim nächsten Versuch neu vom Server holen.
            _schluessel = null;
            _nichtVor = DateTime.UtcNow + Pause;
        }
        // Eigener Text: Die Adresse mit dem Schlüssel darf in kein Protokoll.
        if (!antwort.IsSuccessStatusCode) throw new HttpRequestException($"Mapbox antwortet {(int)antwort.StatusCode}");
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    private static async Task<string> SchluesselAsync()
    {
        if (_schluessel is { } da) return da;
        await _einer.WaitAsync();
        try
        {
            if (_schluessel is { } inzwischen) return inzwischen;
            if (DateTime.UtcNow < _nichtVor) throw new HttpRequestException("Schlüssel für Satellitenbilder fehlt noch");
            _nichtVor = DateTime.UtcNow + Pause;
            var neu = SchluesselAus(await _http.GetStringAsync(AppConfig.ApiBase + "/navi/satellit.json"));
            if (neu == null) Meldung.Notiz("SATELLIT", "Server liefert keinen Schlüssel");
            return _schluessel = neu ?? throw new HttpRequestException("Server liefert keinen Schlüssel für Satellitenbilder");
        }
        finally { _einer.Release(); }
    }

    private static HttpClient NeuerClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", MapQuellen.UA);
        return http;
    }
}
