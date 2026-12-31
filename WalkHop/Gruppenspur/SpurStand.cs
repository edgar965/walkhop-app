using System.Text.Json;

namespace WalkHop;

/// <summary>Ein Mitglied mit seinem letzten Weg. <paramref name="Weg"/> ist an jeder Autofahrt getrennt.</summary>
public sealed record SpurPerson(long Id, string Name, bool Ich, SpurPunkt? Ort, IReadOnlyList<IReadOnlyList<SpurPunkt>> Weg);

/// <summary>Stand der Gruppenspur, wie der Server ihn liefert. <paramref name="Groesse"/> ist die Höchstzahl der
/// Mitglieder; null von einem Server, der sie noch nicht kennt.</summary>
public sealed record SpurStand(long Fassung, bool Ersteller, IReadOnlyList<SpurPerson> Personen, int? Groesse)
{
    /// <summary>Liest die Antwort; null, wenn der Server nur die Fassung nennt, also nichts Neues hat.</summary>
    public static SpurStand? Lesen(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var wurzel = doc.RootElement;
        if (!wurzel.TryGetProperty("mitglieder", out var mitglieder)) return null;
        var personen = new List<SpurPerson>();
        foreach (var m in mitglieder.EnumerateArray())
            personen.Add(new SpurPerson(m.GetProperty("id").GetInt64(), m.GetProperty("name").GetString() ?? "",
                m.GetProperty("ich").GetBoolean(), Punkt(m.GetProperty("ort")), Teile(m.GetProperty("weg"))));
        int? groesse = wurzel.TryGetProperty("groesse", out var g) ? g.GetInt32() : null;
        return new SpurStand(wurzel.GetProperty("fassung").GetInt64(), wurzel.GetProperty("ersteller").GetBoolean(), personen, groesse);
    }

    private static SpurPunkt? Punkt(JsonElement e)
        => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 3
            ? new SpurPunkt((long)e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble(), e.GetArrayLength() > 3) : null;

    private static List<IReadOnlyList<SpurPunkt>> Teile(JsonElement weg)
    {
        var teile = new List<IReadOnlyList<SpurPunkt>>();
        List<SpurPunkt>? teil = null;
        if (weg.ValueKind != JsonValueKind.Array) return teile;
        foreach (var e in weg.EnumerateArray())
        {
            if (Punkt(e) is not { } p) continue;
            if (teil == null || p.NachFahrt) teile.Add(teil = new List<SpurPunkt>());
            teil.Add(p);
        }
        return teile;
    }

    /// <summary>Alter eines Ortes als Textschlüssel aus <see cref="Texte"/> mit Zahl.</summary>
    public static (string Schluessel, long Zahl) Alter(long zeit, long jetzt)
    {
        long min = Math.Max(0, jetzt - zeit) / 60;
        if (min < 2) return ("alter_jetzt", 0);
        if (min < 60) return ("alter_min", min);
        if (min < 48 * 60) return ("alter_std", min / 60);
        return ("alter_tage", min / (24 * 60));
    }
}
