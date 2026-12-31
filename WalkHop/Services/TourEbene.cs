using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using NetTopologySuite.Geometries;

namespace WalkHop;

/// <summary>Zeichnet die gefilterten Touren auf die Karte, so genau, wie die Vergrößerung es braucht
/// (<see cref="Linienzug"/>): weit weg wenige Punkte, nah alle. Die Linie liegt damit dort, wo ein Tipp sie sucht.</summary>
internal sealed class TourEbene
{
    private IReadOnlyList<TourInfo> _touren = [];
    private int _stufe;
    private int _lauf;   // ein neuerer Auftrag überholt einen, der noch im Hintergrund rechnet

    public MemoryLayer Ebene { get; } = new("Touren") { Style = null };

    /// <summary>Neue Auswahl anzeigen; <paramref name="linien"/> kommt aus <see cref="Bauen"/>. Nur auf dem Hauptfaden.</summary>
    public void Setzen(IReadOnlyList<TourInfo> touren, List<IFeature> linien, int stufe)
    {
        _lauf++;
        _touren = touren;
        _stufe = stufe;
        Ebene.Features = linien;
        Ebene.DataHasChanged();
    }

    /// <summary>Nach dem Zoomen: Linien neu rechnen, wenn die Stufe eine andere ist. Nur auf dem Hauptfaden.</summary>
    public void NachZoom(double aufloesung)
    {
        int stufe = Linienzug.Stufe(aufloesung);
        if (stufe == _stufe || _touren.Count == 0) return;
        _stufe = stufe;
        var touren = _touren;
        int lauf = ++_lauf;
        _ = Task.Run(() =>
        {
            var linien = Bauen(touren, stufe);
            Hauptfaden.Tun(() =>
            {
                if (lauf != _lauf) return;
                Ebene.Features = linien;
                Ebene.DataHasChanged();
            });
        });
    }

    /// <summary>Reine Rechnung ohne Oberfläche, läuft im Hintergrund.</summary>
    public static List<IFeature> Bauen(IReadOnlyList<TourInfo> touren, int stufe)
    {
        var features = new List<IFeature>(touren.Count);
        double toleranz = Linienzug.Toleranz(stufe);
        foreach (var t in touren)
        {
            if (t.Route.Count >= 2) features.Add(Linie(t, toleranz));
            else if (t.Start is { } s) features.Add(Startpunkt(s.lat, s.lon, t.Farbe));
        }
        return features;
    }

    private static GeometryFeature Linie(TourInfo t, double toleranz)
    {
        var punkte = t.Route.Select(p => SphericalMercator.FromLonLat(p.lon, p.lat)).ToList();
        var ecken = Linienzug.Vereinfachen(punkte, toleranz).Select(p => new Coordinate(p.x, p.y)).ToArray();
        var f = new GeometryFeature { Geometry = new LineString(ecken) };
        int breite = t.HatFacette("qualitytour") ? 5 : 3;
        f.Styles.Add(new VectorStyle { Line = new Pen(KarteHelfer.Farbe(t.Farbe), breite) { PenStyle = PenStyle.Solid } });
        return f;
    }

    // Tour ohne Verlauf: nur ihr Startpunkt ist bekannt.
    private static GeometryFeature Startpunkt(double lat, double lon, string farbe)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        var f = new GeometryFeature { Geometry = new NetTopologySuite.Geometries.Point(x, y) };
        f.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse, SymbolScale = 0.55,
            Fill = new Mapsui.Styles.Brush(KarteHelfer.Farbe(farbe)),
            Outline = new Pen(Mapsui.Styles.Color.White, 2),
        });
        return f;
    }
}
