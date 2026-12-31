using Mapsui;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using NetTopologySuite.Geometries;

namespace WalkHop;

/// <summary>Zeichnet gewanderte Linien: farbig mit dunklerem Rand im selben Ton, denn Gelb allein geht auf den hellen und
/// gelben Straßen der Karte unter.</summary>
internal static class KartenWeg
{
    /// <summary>Linien mit weniger als zwei Punkten fallen weg.</summary>
    internal static List<IFeature> Zeichnen(IEnumerable<IReadOnlyList<SpurPunkt>> teile, string farbe)
    {
        var linien = teile.Where(t => t.Count > 1).Select(Linie).ToList();
        // Erst alle Ränder, dann alle Linien, sonst läge ein Rand über einer anderen Linie.
        return Strich(linien, Farbton.Dunkler(farbe, 0.45), 7).Concat(Strich(linien, farbe, 5)).ToList();
    }

    private static LineString Linie(IReadOnlyList<SpurPunkt> punkte) => new(punkte.Select(p =>
    {
        var (x, y) = SphericalMercator.FromLonLat(p.Lon, p.Lat);
        return new Coordinate(x, y);
    }).ToArray());

    private static IEnumerable<IFeature> Strich(IEnumerable<LineString> linien, string farbe, double breite)
        => linien.Select(l =>
        {
            var f = new GeometryFeature { Geometry = l };
            f.Styles.Add(new VectorStyle { Line = new Pen(KarteHelfer.Farbe(farbe), breite) });
            return (IFeature)f;
        });
}
