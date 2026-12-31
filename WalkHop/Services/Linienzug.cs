namespace WalkHop;

/// <summary>Lässt Punkte einer Linie weg, die man bei der aktuellen Vergrößerung nicht sieht (Douglas-Peucker).
/// Rechnet in Karteneinheiten (Web-Mercator); die Auflösung der Karte sind Karteneinheiten je Bildpunkt.
///
/// Gemessen, nicht wieder vorschlagen: jeden n-ten Punkt nehmen (bis 31.12.2026, 36 je Tour). Von 1226 Touren lagen
/// 295 über 200 m neben ihrem Weg, der Berliner Mauerweg 3,5 km; ein Tipp auf die sichtbare Linie traf die Tour nicht.
/// Eine feste Toleranz von 5 bis 40 m spart nichts (Touren haben höchstens 337 Punkte), darum nach Vergrößerung.
/// Ablage: _wegwerf/empf/linie_messen.py und linie_messen2.py.</summary>
public static class Linienzug
{
    // Stadtplan (0,6 je Bildpunkt) bis Kontinent (39.000): außerhalb ändert sich an den Linien nichts mehr.
    private const int KleinsteStufe = -1, GroessteStufe = 15, StufeOhneKarte = 6;

    /// <summary>Halbe bis ganze Bildpunkte als Zweierpotenz: Erst eine Verdopplung der Vergrößerung lohnt neue Linien.</summary>
    public static int Stufe(double aufloesung)
        => aufloesung > 0 && double.IsFinite(aufloesung)
            ? Math.Clamp((int)Math.Floor(Math.Log2(aufloesung)), KleinsteStufe, GroessteStufe)
            : StufeOhneKarte;   // die Karte hat noch keine Größe; nach dem ersten Zoom wird neu gezeichnet

    /// <summary>Größte erlaubte Abweichung in Karteneinheiten, höchstens ein Bildpunkt.</summary>
    public static double Toleranz(int stufe) => Math.Pow(2, stufe);

    /// <summary>Die Punkte, die bleiben müssen, damit die Linie nirgends weiter als <paramref name="toleranz"/>
    /// abweicht. Anfang und Ende bleiben immer.</summary>
    public static List<(double x, double y)> Vereinfachen(IReadOnlyList<(double x, double y)> linie, double toleranz)
    {
        if (linie.Count <= 2) return [.. linie];
        var bleibt = new bool[linie.Count];
        bleibt[0] = bleibt[^1] = true;
        var offen = new Stack<(int von, int bis)>();   // Stapel statt Rekursion: lange Linien sprengen sonst den Aufrufstapel
        offen.Push((0, linie.Count - 1));
        while (offen.TryPop(out var teil))
        {
            double weiteste = toleranz;
            int bei = -1;
            for (int i = teil.von + 1; i < teil.bis; i++)
            {
                double d = Abstand(linie[i], linie[teil.von], linie[teil.bis]);
                if (d > weiteste) { weiteste = d; bei = i; }
            }
            if (bei < 0) continue;
            bleibt[bei] = true;
            offen.Push((teil.von, bei));
            offen.Push((bei, teil.bis));
        }
        var ergebnis = new List<(double x, double y)>();
        for (int i = 0; i < linie.Count; i++)
            if (bleibt[i]) ergebnis.Add(linie[i]);
        return ergebnis;
    }

    /// <summary>Abstand zur Strecke a–b, nicht zur Geraden: Bei Rundwegen liegen a und b auf demselben Punkt.</summary>
    internal static double Abstand((double x, double y) p, (double x, double y) a, (double x, double y) b)
    {
        double bx = b.x - a.x, by = b.y - a.y, px = p.x - a.x, py = p.y - a.y;
        double laenge2 = bx * bx + by * by;
        double t = laenge2 > 0 ? Math.Clamp((px * bx + py * by) / laenge2, 0, 1) : 0;
        double dx = px - t * bx, dy = py - t * by;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
