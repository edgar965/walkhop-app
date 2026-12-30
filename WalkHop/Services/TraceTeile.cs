namespace WalkHop;

/// <summary>Setzt eine auf Wege gelegte Tour wieder zusammen. Findet Valhalla zwischen zwei Punkten keinen Weg,
/// kommt der Rest der Tour als „alternates“ zurück; wer nur „trip“ nimmt, verliert ihn. Gemessen am 30.12.2026:
/// „Wanderweg Joachimsthal - Gaststätte Spring“ endete nach 3,1 von 6,7 km mit „Ziel erreicht“.</summary>
public static class TraceTeile
{
    private const double NaheMeter = 100;

    /// <summary>Alle Teile in Reihenfolge, Lücken mit den Punkten der Tour gefüllt. Reicht die Antwort schon vom
    /// Anfang bis zum Ende der Tour, bleibt sie unverändert.</summary>
    public static RouteErgebnis Verbinden(RouteErgebnis erster, IReadOnlyList<RouteErgebnis> weitere,
        List<(double lat, double lon)> tour)
    {
        var teile = new[] { erster }.Concat(weitere).Where(t => t.Punkte.Count >= 2).ToList();
        if (teile.Count == 0) return erster;
        bool anfangDa = Abstand(teile[0].Punkte[0], tour[0]) < NaheMeter;
        bool endeDa = Abstand(teile[^1].Punkte[^1], tour[^1]) < NaheMeter;
        if (teile.Count == 1 && anfangDa && endeDa) return erster;

        var kum = NavGeo.Kumulativ(tour);
        var punkte = new List<(double lat, double lon)>();
        var manoever = new List<Manoever>();
        int stelle = 0;                 // bis zu diesem Tourpunkt ist die Tour abgedeckt
        if (!anfangDa)
        {
            stelle = NaechsterPunkt(teile[0].Punkte[0], tour, kum, 0, 0);
            punkte.AddRange(tour.Take(stelle));
        }
        for (int n = 0; n < teile.Count; n++)
        {
            var teil = teile[n];
            if (n > 0)
            {
                int bis = NaechsterPunkt(teil.Punkte[0], tour, kum, stelle, kum[stelle]);
                for (int i = stelle + 1; i < bis; i++) punkte.Add(tour[i]);
                stelle = Math.Max(stelle, bis);
            }
            int versatz = punkte.Count;
            // „Ziel erreicht“ (Typ 4–6) gehört nur ans Ende der Tour, nicht vor jede Lücke.
            bool letzter = n == teile.Count - 1 && endeDa;
            manoever.AddRange(teil.Manoever.Where(m => letzter || m.Typ is < 4 or > 6)
                .Select(m => m with { BeginIndex = m.BeginIndex + versatz }));
            punkte.AddRange(teil.Punkte);
            stelle = NaechsterPunkt(teil.Punkte[^1], tour, kum, stelle, kum[stelle] + teil.Km * 1000);
        }
        if (!endeDa) punkte.AddRange(tour.Skip(stelle + 1));

        double teileKm = teile.Sum(t => t.Km), teileMin = teile.Sum(t => t.Minuten);
        double meter = NavGeo.Kumulativ(punkte)[^1];
        double km = Math.Max(teileKm, meter / 1000);
        double minuten = teileKm > 0 ? teileMin * km / teileKm : teileMin;   // Lücken im selben Tempo
        return new RouteErgebnis(punkte, km, minuten, manoever);
    }

    // Nächster Tourpunkt ab „von“. Liegen mehrere ähnlich nah (Rundweg, Hin- und Rückweg), zählt der, der am
    // besten zur bisherigen Strecke passt.
    private static int NaechsterPunkt((double lat, double lon) p, List<(double lat, double lon)> tour, double[] kum,
        int von, double erwartet)
    {
        double min = double.MaxValue;
        for (int i = von; i < tour.Count; i++) min = Math.Min(min, Abstand(p, tour[i]));
        int best = von;
        double bestDiff = double.MaxValue;
        for (int i = von; i < tour.Count; i++)
        {
            double diff = Math.Abs(kum[i] - erwartet);
            if (Abstand(p, tour[i]) <= min + 50 && diff < bestDiff) { best = i; bestDiff = diff; }
        }
        return best;
    }

    private static double Abstand((double lat, double lon) a, (double lat, double lon) b)
        => NavGeo.Haversine(a.lat, a.lon, b.lat, b.lon);
}
