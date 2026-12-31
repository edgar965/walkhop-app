using System.Text.Json;

namespace WalkHop;

/// <summary>Eine fertige Kartendatei (MBTiles). Sie ergänzt die davor.</summary>
/// <param name="Bis">Höchste Zoomstufe, die mit dieser und allen Dateien davor da ist.</param>
public record KartenTeil(int Bis, int Kacheln, long Groesse, string Sha256, string Url);

/// <summary>Fertige Karte einer Region, wie sie karten.json unter „karte“ nennt (djangoCode/core/karten_dateien.py).
/// Die Dateien liegen auf GitHub. Regionen ohne sie laden weiter einzelne Kacheln.</summary>
public record RegionsKarte(string Stand, IReadOnlyList<KartenTeil> Teile)
{
    public int[] Stufen => Teile.Select(t => t.Bis).ToArray();

    /// <summary>Die Dateien, die man für diese Zoomstufe braucht. Auch Stufen dazwischen: 15 braucht die Datei bis 16.</summary>
    public IReadOnlyList<KartenTeil> Bis(int stufe) =>
        Teile.Where((_, i) => i == 0 || Teile[i - 1].Bis < stufe).ToList();

    /// <summary>null, wenn die Region keine fertige Karte hat oder die Angaben nicht brauchbar sind.</summary>
    public static RegionsKarte? Parse(JsonElement region)
    {
        if (!region.TryGetProperty("karte", out var k) || k.ValueKind != JsonValueKind.Object
            || !k.TryGetProperty("teile", out var arr) || arr.ValueKind != JsonValueKind.Array) return null;
        string stand = Str(k, "stand");
        var teile = arr.EnumerateArray().Select(Teil).ToList();
        bool aufsteigend = teile.Zip(teile.Skip(1)).All(p => p.First?.Bis < p.Second?.Bis);
        return stand.Length > 0 && teile.Count > 0 && aufsteigend && teile.All(t => t != null)
            ? new RegionsKarte(stand, teile.Select(t => t!).ToList()) : null;
    }

    private static KartenTeil? Teil(JsonElement t)
    {
        if (t.ValueKind != JsonValueKind.Object) return null;
        string url = Str(t, "url"), sha = Str(t, "sha256");
        long bis = Zahl(t, "bis"), kacheln = Zahl(t, "kacheln"), groesse = Zahl(t, "groesse");
        return url.StartsWith("https://", StringComparison.Ordinal) && sha.Length == 64
            && bis is > 0 and <= 20 && kacheln is > 0 and <= int.MaxValue && groesse > 0
            ? new KartenTeil((int)bis, (int)kacheln, groesse, sha, url) : null;
    }

    private static long Zahl(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var z) ? z : 0;

    private static string Str(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
