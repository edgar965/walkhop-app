using System.Text.Json;

namespace WalkHop;

/// <summary>Eine Datei des Offline-Pakets auf dem Server (gzip) mit Prüfsumme der gepackten Fassung.</summary>
public record RoutingDatei(string Url, long Groesse, string Sha256);

/// <summary>Straßennetz und Ortsliste einer Region, wie sie karten.json unter „routing" nennt.</summary>
public record RoutingPaket(string Stand, RoutingDatei Netz, RoutingDatei Orte)
{
    /// <summary>Kachelformat, das die Valhalla-Bibliothek in dieser App liest (tools/routing_bauen.py: FASSUNG).</summary>
    public const string Fassung = "valhalla-3";

    public long Groesse => Netz.Groesse + Orte.Groesse;

    /// <summary>null, wenn die Region kein Paket hat oder es zu dieser App nicht passt.</summary>
    public static RoutingPaket? Parse(JsonElement region)
    {
        if (!region.TryGetProperty("routing", out var r) || r.ValueKind != JsonValueKind.Object) return null;
        if (Str(r, "fassung") != Fassung) return null;
        return Datei(r, "netz") is { } netz && Datei(r, "orte") is { } orte
            ? new RoutingPaket(Str(r, "stand"), netz, orte) : null;
    }

    private static RoutingDatei? Datei(JsonElement r, string name)
    {
        if (!r.TryGetProperty(name, out var d) || d.ValueKind != JsonValueKind.Object) return null;
        string url = Str(d, "url"), sha = Str(d, "sha256");
        long groesse = d.TryGetProperty("groesse", out var g) && g.ValueKind == JsonValueKind.Number
            && g.TryGetInt64(out var n) ? n : 0;
        return url.StartsWith('/') && sha.Length == 64 && groesse > 0 ? new RoutingDatei(url, groesse, sha) : null;
    }

    private static string Str(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
