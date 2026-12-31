namespace WalkHop;

/// <summary>Kartenbilder entlang eines Weges: alle, die höchstens so viele Kilometer daneben liegen. Die feinste
/// Stufe nur dicht am Weg, sonst wäre sie allein drei Viertel des Downloads. Reine Rechnung, ohne Karte testbar.
/// Gemessen an je 10 echten Touren (31.12.2026, `_wegwerf/evaluierung/korridor_nah.py`), 3 km Streifen:
/// Tour 5–15 km 290 Bilder, 15–30 km 580, 30–80 km 1.080. Das Rechteck vorher ließ bei langen Touren ohne Hinweis
/// die feinste Stufe weg.</summary>
public static class Streifen
{
    public const int MinZoom = 11, MaxZoom = 16;
    /// <summary>Breite der feinsten Stufe je Seite.</summary>
    public const double NahKm = 0.5;
    private const double Schritt = 250;   // Meter zwischen den Stützpunkten
    private const double ErdumfangKm = 40075.017;

    /// <summary>Gleichmäßige Stützpunkte: lange Geraden bekommen welche dazu, dichte Aufzeichnungen verlieren welche.</summary>
    public static List<(double lat, double lon)> Stuetzpunkte(IReadOnlyList<(double lat, double lon)> weg)
    {
        var aus = new List<(double lat, double lon)>();
        if (weg.Count == 0) return aus;
        aus.Add(weg[0]);
        for (int i = 1; i < weg.Count; i++)
        {
            var (a, b) = (weg[i - 1], weg[i]);
            int n = Math.Max(1, (int)(NavGeo.Haversine(a.lat, a.lon, b.lat, b.lon) / Schritt));
            for (int k = 1; k <= n; k++)
            {
                var p = (lat: a.lat + (b.lat - a.lat) * k / n, lon: a.lon + (b.lon - a.lon) * k / n);
                if (NavGeo.Haversine(aus[^1].lat, aus[^1].lon, p.lat, p.lon) >= Schritt / 2) aus.Add(p);
            }
        }
        if (aus[^1] != weg[^1]) aus.Add(weg[^1]);
        return aus;
    }

    /// <summary>Kacheln (Stufe, Spalte, Zeile) im Streifen, grobe Stufen zuerst, jede einmal.</summary>
    public static IEnumerable<(int z, int x, int y)> Kacheln(IReadOnlyList<(double lat, double lon)> stuetzpunkte, double km,
        int minZoom = MinZoom, int maxZoom = MaxZoom)
    {
        for (int z = minZoom; z <= maxZoom; z++)
        {
            double breite = z == MaxZoom ? Math.Min(km, NahKm) : km;
            var schon = new HashSet<(int, int)>();
            foreach (var (lat, lon) in stuetzpunkte)
            {
                double phi = lat * Math.PI / 180, welt = 1 << z;
                double x = (lon + 180) / 360 * welt;
                double y = (1 - Math.Log(Math.Tan(phi) + 1 / Math.Cos(phi)) / Math.PI) / 2 * welt;
                double r = breite / (ErdumfangKm * Math.Cos(phi) / welt);   // Streifen in Kachelbreiten
                for (int i = (int)Math.Floor(x - r); i <= (int)Math.Floor(x + r); i++)
                    for (int j = (int)Math.Floor(y - r); j <= (int)Math.Floor(y + r); j++)
                    {
                        if (i < 0 || j < 0 || i >= welt || j >= welt) continue;
                        double dx = Math.Max(Math.Max(i - x, 0), x - i - 1), dy = Math.Max(Math.Max(j - y, 0), y - j - 1);
                        if (dx * dx + dy * dy <= r * r && schon.Add((i, j))) yield return (z, i, j);
                    }
            }
        }
    }
}
