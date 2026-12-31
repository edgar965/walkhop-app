using System.Globalization;
using System.Text.Json;

namespace WalkHop;

/// <summary>Eine GPS-Messung mit Genauigkeit in Metern. <see cref="Lesen"/> versteht <c>gps_track.jsonl</c>, in das die App
/// bis 31.12.2026 jede Messung schrieb (Zeit in UTC auf die Sekunde); gebraucht wird es für
/// <see cref="RoutenUebernahme"/>. MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public readonly record struct GpsZeile(DateTimeOffset Zeit, double Lat, double Lon, double Genauigkeit)
{
    private const string ZeitFormat = "yyyy-MM-ddTHH:mm:ssZ";
    private const string Anfang = "{\"t\":\"";

    /// <summary>Liest die Messungen ab <paramref name="ab"/>. Halbe Zeilen (App beim Schreiben beendet) werden
    /// übergangen.</summary>
    public static IEnumerable<GpsZeile> Lesen(TextReader datei, DateTimeOffset ab)
    {
        string grenze = ab.UtcDateTime.ToString(ZeitFormat, CultureInfo.InvariantCulture);
        while (datei.ReadLine() is { } zeile)
        {
            if (!zeile.StartsWith(Anfang, StringComparison.Ordinal)) continue;
            if (string.CompareOrdinal(zeile, Anfang.Length, grenze, 0, grenze.Length) < 0) continue;
            if (Eine(zeile) is { } messung) yield return messung;
        }
    }

    private static GpsZeile? Eine(string zeile)
    {
        try
        {
            using var doc = JsonDocument.Parse(zeile);
            var w = doc.RootElement;
            return new GpsZeile(w.GetProperty("t").GetDateTimeOffset(), w.GetProperty("lat").GetDouble(),
                w.GetProperty("lon").GetDouble(), w.GetProperty("acc").GetDouble());
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        { return null; }
    }
}
