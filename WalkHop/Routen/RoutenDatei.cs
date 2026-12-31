using System.Globalization;
using System.Text;

namespace WalkHop;

/// <summary>Das Format von <c>routen/JJJJ-MM-TT.csv</c>: je Wegpunkt eine Zeile „Unix-Sekunden,Breite,Länge", dahinter
/// „,1", wenn davor eine Autofahrt lag. Sechs Nachkommastellen sind 0,1 m; eine Zeile hat etwa 32 Byte.
///
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public static class RoutenDatei
{
    private static readonly CultureInfo _ci = CultureInfo.InvariantCulture;   // nie mit deutschem Komma

    public static string Schreiben(SpurPunkt p)
        => string.Create(_ci, $"{p.Zeit},{p.Lat:0.######},{p.Lon:0.######}{(p.NachFahrt ? ",1" : "")}\n");

    public static string Schreiben(IEnumerable<SpurPunkt> punkte)
    {
        var text = new StringBuilder();
        foreach (var p in punkte) text.Append(Schreiben(p));
        return text.ToString();
    }

    /// <summary>Übergeht beschädigte Zeilen. Eine letzte Zeile ohne Zeilenende zählt nicht: Wurde die App beim Schreiben
    /// beendet, fehlen vielleicht Ziffern, und der Punkt läge kilometerweit daneben.</summary>
    public static List<SpurPunkt> Lesen(string text)
    {
        var punkte = new List<SpurPunkt>();
        int anfang = 0;
        for (int ende; (ende = text.IndexOf('\n', anfang)) >= 0; anfang = ende + 1)
            if (Zeile(text[anfang..ende]) is { } p) punkte.Add(p);
        return punkte;
    }

    // Zeiten von 2001 bis 2286 haben zehn Ziffern. Mehr sind es, wenn eine abgebrochene Zeile davor steht.
    private const int ZeitZiffern = 10;

    private static SpurPunkt? Zeile(string zeile)
    {
        var f = zeile.Split(',');
        if (f.Length is not (3 or 4) || (f.Length == 4 && f[3] != "1")) return null;
        if (f[0].Length != ZeitZiffern || !long.TryParse(f[0], NumberStyles.None, _ci, out long zeit)) return null;
        if (!Grad(f[1], 90, out double lat) || !Grad(f[2], 180, out double lon)) return null;
        return new SpurPunkt(zeit, lat, lon, f.Length == 4);
    }

    private static bool Grad(string text, double grenze, out double wert)
        => double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, _ci, out wert)
           && Math.Abs(wert) <= grenze;
}
