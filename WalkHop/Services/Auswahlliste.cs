namespace WalkHop;

/// <summary>Beschriftungen für Auswahlfenster. Die geben nur den angetippten Text zurück: Heißen zwei Einträge
/// gleich, wäre immer der erste gemeint (30.12.2026: zwei „Am Wiesenrand“ unter „Wohin?“, beide führten zum
/// selben Ziel).</summary>
public static class Auswahlliste
{
    /// <summary>Je Eintrag ein eigener Text in derselben Reihenfolge. Nur gleichnamige bekommen ihre Entfernung
    /// dazu; sind auch die gleich, eine laufende Nummer.</summary>
    public static string[] Eindeutig(IReadOnlyList<(string Name, double Meter)> eintraege, bool imperial)
    {
        var anzahl = eintraege.GroupBy(e => e.Name).ToDictionary(g => g.Key, g => g.Count());
        var vergeben = new HashSet<string>();
        return eintraege.Select(e =>
        {
            string text = anzahl[e.Name] > 1 ? $"{e.Name} · {Format.Strecke(e.Meter, imperial)}" : e.Name;
            string eigen = text;
            for (int nr = 2; !vergeben.Add(eigen); nr++) eigen = $"{text} ({nr})";
            return eigen;
        }).ToArray();
    }
}
