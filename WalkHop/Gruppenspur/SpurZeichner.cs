using Mapsui;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using NetTopologySuite.Geometries;
using Color = Mapsui.Styles.Color;
using Brush = Mapsui.Styles.Brush;
using Font = Mapsui.Styles.Font;

namespace WalkHop;

/// <summary>Zeichnet die Gruppe auf beide Karten: je Mitglied eine Farbe, sein letzter Weg als Linie und am Ende sein Name
/// mit dem Alter. Wer gerade live sendet, bekommt statt des Endpunkts den laufenden Marker.</summary>
public static class SpurZeichner
{
    // Kräftige Farben, die sich von Grün (Wald), Blau (Wasser, eigene Route) und Rot (Knöpfe) der Karte absetzen.
    private static readonly string[] Farben = { "#7c3aed", "#db2777", "#ea580c", "#0f766e", "#a16207", "#be123c", "#4338ca", "#854d0e" };

    /// <summary>Farbe des Mitglieds; sie hängt nur an der Reihenfolge in der Gruppe und ist auf allen Handys gleich.</summary>
    public static string Farbe(int platz) => Farben[platz % Farben.Length];

    /// <summary>Alles, was die Gruppen-Ebene zeigen soll.</summary>
    public static List<IFeature> Gruppe(List<GruppenMitglied> live)
    {
        var bild = new List<IFeature>();
        var farben = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var personen = GruppenSpur.Stand?.Personen ?? Array.Empty<SpurPerson>();
        for (int i = 0; i < personen.Count; i++)
        {
            farben[personen[i].Name] = Farbe(i);
            if (!personen[i].Ich)   // den eigenen Weg zeichnet die Seite schon
                foreach (var teil in personen[i].Weg)
                    if (teil.Count > 1) bild.Add(Linie(teil, Farbe(i)));
        }
        long jetzt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        for (int i = 0; i < personen.Count; i++)
        {
            var p = personen[i];
            if (p.Ich || p.Ort is not { } ort || live.Any(m => string.Equals(m.Name, p.Name, StringComparison.OrdinalIgnoreCase))) continue;
            bild.Add(Endpunkt(ort, $"{p.Name} · {AlterText(ort.Zeit, jetzt)}", Farbe(i)));
        }
        bild.AddRange(KarteHelfer.GruppenMarker(live, GruppeLive.Anzeigename(), farben).features);
        return bild;
    }

    public static string AlterText(long zeit, long jetzt)
    {
        var (schluessel, zahl) = SpurStand.Alter(zeit, jetzt);
        return L.T(schluessel, zahl);
    }

    private static GeometryFeature Linie(IReadOnlyList<SpurPunkt> teil, string farbe)
    {
        var f = new GeometryFeature { Geometry = new LineString(teil.Select(p => Ort(p)).ToArray()) };
        f.Styles.Add(new VectorStyle { Line = new Pen(Color.White, 7) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round } });
        f.Styles.Add(new VectorStyle { Line = new Pen(Color.FromString(farbe), 4) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round } });
        return f;
    }

    private static GeometryFeature Endpunkt(SpurPunkt ort, string text, string farbe)
    {
        var f = new GeometryFeature { Geometry = new NetTopologySuite.Geometries.Point(Ort(ort)) };
        f.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse, SymbolScale = 0.6,
            Fill = new Brush(Color.White), Outline = new Pen(Color.FromString(farbe), 4),
        });
        f.Styles.Add(new LabelStyle
        {
            Text = text, Offset = new Offset(0, 20), Font = new Font { Size = 12, Bold = true },
            ForeColor = Color.FromString(farbe), BackColor = new Brush(Color.White), Halo = new Pen(Color.White, 2),
        });
        return f;
    }

    private static Coordinate Ort(SpurPunkt p)
    {
        var (x, y) = SphericalMercator.FromLonLat(p.Lon, p.Lat);
        return new Coordinate(x, y);
    }
}
