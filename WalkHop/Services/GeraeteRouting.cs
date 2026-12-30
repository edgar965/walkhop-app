using System.Text.Json;

namespace WalkHop;

/// <summary>Ein Routenrechner auf dem Gerät für genau ein Straßennetz. Anfrage und Antwort sind
/// Valhalla-JSON, wie beim Server. null = Aufruf gescheitert.</summary>
public interface IRoutenRechner : IDisposable
{
    string? Route(string anfrage);
    string? Trace(string anfrage);
}

/// <summary>Ein geladenes Straßennetz: Datei und Gebiet (bbox der Region).</summary>
public record RoutingGebiet(string Id, string TarPfad, double MinLon, double MinLat, double MaxLon, double MaxLat)
{
    public bool Enthaelt(double lat, double lon) =>
        lat >= MinLat && lat <= MaxLat && lon >= MinLon && lon <= MaxLon;
}

/// <summary>Rechnet Routen auf dem Gerät, wenn alle Punkte in EINER geladenen Region liegen. Liefert sonst
/// null, dann fragt <see cref="RouteService"/> den Server. MAUI-frei: Plattform und Ablage hängen sich über
/// die Delegaten ein, im Test bleiben sie null.</summary>
public static class GeraeteRouting
{
    /// <summary>Baut den Rechner zu einer Tar-Datei; null auf Plattformen ohne Valhalla-Bibliothek.</summary>
    public static Func<string, IRoutenRechner?>? Fabrik;

    /// <summary>Die geladenen Straßennetze (RoutingSpeicher).</summary>
    public static Func<IReadOnlyList<RoutingGebiet>>? Gebiete;

    // Wie TraceRouteView.MAX_PUNKTE auf dem Server.
    private const int MaxTracePunkte = 700;

    // Der Rechner verträgt keine gleichzeitigen Aufrufe.
    private static readonly SemaphoreSlim _sperre = new(1, 1);
    private static IRoutenRechner? _rechner;
    private static string? _rechnerPfad;

    public static bool Verfuegbar => Fabrik != null;

    public static Task<string?> RouteAsync(IReadOnlyList<(double lat, double lon)> punkte, string costing,
        Dictionary<string, object> optionen, string sprache, int alternates) =>
        RechneAsync(punkte, r => r.Route(RouteJson(punkte, costing, optionen, sprache, alternates)));

    public static Task<string?> TraceAsync(IReadOnlyList<(double lat, double lon)> spur, string costing, string sprache) =>
        RechneAsync(spur, r => r.Trace(TraceJson(spur, costing, sprache)));

    /// <summary>Anfrage wie sie der Server an Valhalla schickt: Optionen unter dem costing-Schlüssel.</summary>
    public static string RouteJson(IReadOnlyList<(double lat, double lon)> punkte, string costing,
        Dictionary<string, object> optionen, string sprache, int alternates)
    {
        var body = new Dictionary<string, object>
        {
            ["locations"] = punkte.Select(p => new { p.lat, p.lon }).ToArray(),
            ["costing"] = costing,
            ["costing_options"] = new Dictionary<string, object> { [costing] = optionen },
            ["language"] = sprache,
            ["units"] = "kilometers",
        };
        if (alternates > 0 && punkte.Count == 2) body["alternates"] = alternates;
        return JsonSerializer.Serialize(body);
    }

    public static string TraceJson(IReadOnlyList<(double lat, double lon)> spur, string costing, string sprache)
    {
        var duenn = Ausduennen(spur);
        var body = new Dictionary<string, object>
        {
            ["shape"] = duenn.Select(p => new { p.lat, p.lon }).ToArray(),
            ["costing"] = costing,
            ["shape_match"] = "map_snap",
            ["language"] = sprache,
            ["units"] = "kilometers",
        };
        // Dieselben Wege wie beim Routen erlauben. Gemessen am 30.12.2026 (_wegwerf/trace_stufe.txt): Ohne Angabe zerfiel
        // eine Spur über den Risco de Famara in 4 Teile mit 0,88 von 2,39 km, mit Stufe 2 blieb sie ganz.
        if (costing == "pedestrian")
            body["costing_options"] = new { pedestrian = new { max_hiking_difficulty = RouteService.WanderStufe } };
        return JsonSerializer.Serialize(body);
    }

    /// <summary>Vergisst den offenen Rechner, bevor sein Straßennetz ersetzt oder gelöscht wird.</summary>
    public static async Task SchliessenAsync()
    {
        await _sperre.WaitAsync();
        try { Verwerfen(); }
        finally { _sperre.Release(); }
    }

    private static List<(double lat, double lon)> Ausduennen(IReadOnlyList<(double lat, double lon)> spur)
    {
        if (spur.Count <= MaxTracePunkte) return spur.ToList();
        double schritt = spur.Count / (double)MaxTracePunkte;
        var aus = Enumerable.Range(0, MaxTracePunkte).Select(i => spur[(int)(i * schritt)]).ToList();
        aus[^1] = spur[^1];
        return aus;
    }

    private static async Task<string?> RechneAsync(IReadOnlyList<(double lat, double lon)> punkte,
        Func<IRoutenRechner, string?> aufruf)
    {
        if (Fabrik == null || punkte.Count < 2) return null;
        var gebiet = Gebiete?.Invoke().FirstOrDefault(g => punkte.All(p => g.Enthaelt(p.lat, p.lon)));
        if (gebiet == null) return null;
        await _sperre.WaitAsync();
        try
        {
            // Nie auf dem Hauptfaden: Der erste Aufruf liest das Netz ein.
            var roh = await Task.Run(() => Rechner(gebiet.TarPfad) is { } r ? aufruf(r) : null);
            if (roh == null) { Meldung.Notiz("ROUTING", "Gerät: kein Ergebnis"); return null; }
            using var doc = JsonDocument.Parse(roh);
            if (doc.RootElement.TryGetProperty("trip", out _)) { Meldung.Notiz("ROUTING", "auf dem Gerät gerechnet"); return roh; }
            Meldung.Notiz("ROUTING", "Gerät: " + roh[..Math.Min(roh.Length, 160)]);
            return null;
        }
        catch (Exception ex)
        {
            // Kein Dialog: Der Server übernimmt; ohne Netz meldet der Aufrufer die gescheiterte Route.
            Meldung.Notiz("ROUTING", "Gerät: " + ex.Message);
            Verwerfen();
            return null;
        }
        finally { _sperre.Release(); }
    }

    private static IRoutenRechner? Rechner(string pfad)
    {
        if (_rechner != null && _rechnerPfad == pfad) return _rechner;
        Verwerfen();
        _rechner = Fabrik?.Invoke(pfad);
        _rechnerPfad = pfad;
        return _rechner;
    }

    private static void Verwerfen()
    {
        _rechner?.Dispose();
        _rechner = null;
        _rechnerPfad = null;
    }
}
