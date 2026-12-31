namespace WalkHop;

/// <summary>Zerlegt einen Weg in Linien und misst ihn. Eine neue Linie beginnt nach einer Autofahrt und nach einem Sprung
/// (<see cref="GpsFilter.SpurTrennen"/>): Dazwischen ist nicht bekannt, wo der Weg verlief.
///
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public static class Wegteile
{
    /// <summary>Langsamer ist Pause: Die Zeit zwischen zwei Punkten zählt dann nicht als Gehzeit. Festgelegt, nicht
    /// gemessen; 10 m in 72 s schafft auch ein steiler Anstieg.</summary>
    public const double PauseMs = 0.5 / 3.6;

    public static bool NeueLinie(SpurPunkt davor, SpurPunkt punkt)
        => punkt.NachFahrt || GpsFilter.SpurTrennen(Meter(davor, punkt));

    public static List<List<SpurPunkt>> Teilen(IEnumerable<SpurPunkt> punkte)
    {
        var teile = new List<List<SpurPunkt>>();
        foreach (var p in punkte)
        {
            if (teile.Count == 0 || NeueLinie(teile[^1][^1], p)) teile.Add(new List<SpurPunkt>());
            teile[^1].Add(p);
        }
        return teile;
    }

    /// <summary>Länge und Gehzeit ohne Pausen. Punkte ohne eigene Zeit (aus alten Aufnahmen) geben keine Gehzeit.</summary>
    public static (double Meter, int GehzeitS) Messen(IEnumerable<IReadOnlyList<SpurPunkt>> teile)
    {
        double meter = 0;
        long zeit = 0;
        foreach (var teil in teile)
            for (int i = 1; i < teil.Count; i++)
            {
                double m = Meter(teil[i - 1], teil[i]);
                long s = teil[i].Zeit - teil[i - 1].Zeit;
                meter += m;
                if (s > 0 && m / s >= PauseMs) zeit += s;
            }
        return (meter, (int)Math.Min(zeit, 86_400));
    }

    private static double Meter(SpurPunkt a, SpurPunkt b) => NavGeo.Haversine(a.Lat, a.Lon, b.Lat, b.Lon);
}
