using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WalkHop;

/// <summary>Sucht Orte in den heruntergeladenen Ortslisten (Format: tools/routing_orte.py im Server-Repo,
/// je Eintrag [name, art, rang, lat, lon]). Straßen und Hausnummern sind nicht enthalten.</summary>
public static class OfflineOrte
{
    private const int MaxTreffer = 8;

    public static List<GeoOrt> Suche(IEnumerable<string> pfade, string q)
    {
        var roh = pfade.Where(File.Exists).Select(File.ReadAllText);
        return SucheInListen(roh, q);
    }

    /// <summary>Alle Suchwörter müssen vorkommen. Zuerst genaue Namen, dann Wortanfänge, dann der Rang der Art.</summary>
    public static List<GeoOrt> SucheInListen(IEnumerable<string> listen, string q)
    {
        var suche = Normal(q);
        var woerter = suche.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (woerter.Length == 0) return new();
        var treffer = new List<(int guete, int rang, GeoOrt ort)>();
        foreach (var liste in listen)
        {
            using var doc = JsonDocument.Parse(liste);
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var name = e[0].GetString() ?? "";
                var n = Normal(name);
                if (!woerter.All(n.Contains)) continue;
                int guete = n == suche ? 0 : n.StartsWith(suche) ? 1 : 2;
                treffer.Add((guete, e[2].GetInt32(), new GeoOrt(name, e[3].GetDouble(), e[4].GetDouble())));
            }
        }
        return treffer.OrderBy(t => t.guete).ThenBy(t => t.rang).ThenBy(t => t.ort.Name.Length)
            .Take(MaxTreffer).Select(t => t.ort).ToList();
    }

    // Kleiner ist größer; Ortsteile und Weiler zählen nur, wenn es keine Stadt und kein Dorf gibt.
    // Einwohnerzahlen stehen nicht in den Listen: Bei gleicher Art gewinnt der nähere Ort.
    private static readonly string[] _ortsarten = { "city", "town", "village", "suburb", "hamlet" };

    /// <summary>Größter Ort im Umkreis (Stadt vor Dorf vor Ortsteil) oder null.</summary>
    public static string? Groesster(IEnumerable<string> listen, double lat, double lon, double umkreisKm)
    {
        (int art, double km, string name)? beste = null;
        foreach (var liste in listen)
        {
            using var doc = JsonDocument.Parse(liste);
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                int art = Array.IndexOf(_ortsarten, e[1].GetString());
                if (art < 0) continue;
                double nord = (e[3].GetDouble() - lat) * 111.2;
                double ost = (e[4].GetDouble() - lon) * 111.2 * Math.Cos(lat * Math.PI / 180);
                double km = Math.Sqrt(nord * nord + ost * ost);
                if (km > umkreisKm || (beste is { } b && (b.art, b.km).CompareTo((art, km)) <= 0)) continue;
                beste = (art, km, e[0].GetString() ?? "");
            }
        }
        return beste?.name;
    }

    // „Haria" findet „Haría": Akzente weg, Satzzeichen zu Leerzeichen, klein.
    private static string Normal(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
