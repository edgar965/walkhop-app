using Xunit;

namespace WalkHop.Tests;

/// <summary>Kartenbilder entlang einer Tour. Gegenprobe: jede Kachel im Umfeld einzeln nachmessen, statt der Formel zu
/// glauben, die geprüft wird.</summary>
public class StreifenTests
{
    // Schlangenlinie bei Arrecife (Lanzarote), rund 6 km
    private static readonly List<(double lat, double lon)> _weg =
        [(28.9630, -13.5477), (28.9750, -13.5600), (28.9700, -13.5800), (28.9900, -13.5950)];

    private static double Laenge(int x, int z) => x / (double)(1 << z) * 360 - 180;
    private static double Breite(int y, int z) => Math.Atan(Math.Sinh(Math.PI * (1 - 2.0 * y / (1 << z)))) * 180 / Math.PI;

    /// <summary>Kürzester Abstand in Metern zwischen einem Stützpunkt und der Kachelfläche.</summary>
    private static double Abstand(int z, int x, int y, List<(double lat, double lon)> punkte)
    {
        double west = Laenge(x, z), ost = Laenge(x + 1, z), nord = Breite(y, z), sued = Breite(y + 1, z);
        return punkte.Min(p => NavGeo.Haversine(p.lat, p.lon, Math.Clamp(p.lat, sued, nord), Math.Clamp(p.lon, west, ost)));
    }

    [Theory]
    [InlineData(14, 3.0)]
    [InlineData(15, 1.0)]
    public void Alle_Kacheln_im_Streifen_und_keine_daneben(int zoom, double km)
    {
        var punkte = Streifen.Stuetzpunkte(_weg);
        var drin = Streifen.Kacheln(punkte, km, zoom, zoom).ToHashSet();
        Assert.NotEmpty(drin);
        int x0 = drin.Min(k => k.x) - 2, x1 = drin.Max(k => k.x) + 2, y0 = drin.Min(k => k.y) - 2, y1 = drin.Max(k => k.y) + 2;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                double m = Abstand(zoom, x, y, punkte);
                if (m < km * 990) Assert.Contains((zoom, x, y), drin);
                if (m > km * 1010) Assert.DoesNotContain((zoom, x, y), drin);
            }
    }

    [Fact]
    public void Feinste_Stufe_nur_dicht_am_Weg()
    {
        var punkte = Streifen.Stuetzpunkte(_weg);
        var fein = Streifen.Kacheln(punkte, 3).Where(k => k.z == Streifen.MaxZoom).ToList();
        Assert.NotEmpty(fein);
        Assert.All(fein, k => Assert.True(Abstand(k.z, k.x, k.y, punkte) < Streifen.NahKm * 1010));
    }

    /// <summary>Bis Stufe 15 gewählt: 15 gilt für den ganzen Streifen, 16 fehlt ganz.</summary>
    [Fact]
    public void Groebere_Wahl_laesst_die_feinste_Stufe_weg()
    {
        var punkte = Streifen.Stuetzpunkte(_weg);
        var grob = Streifen.Kacheln(punkte, 3, maxZoom: 15).ToList();
        Assert.Equal(15, grob.Max(k => k.z));
        Assert.Equal(Streifen.Kacheln(punkte, 3).Where(k => k.z <= 15), grob);
    }

    [Fact]
    public void Jede_Kachel_kommt_einmal_und_grobe_Stufen_zuerst()
    {
        var alle = Streifen.Kacheln(Streifen.Stuetzpunkte(_weg), 3).ToList();
        Assert.Equal(alle.Count, alle.Distinct().Count());
        Assert.Equal(alle.Select(k => k.z).Order(), alle.Select(k => k.z));
        Assert.Equal((Streifen.MinZoom, Streifen.MaxZoom), (alle[0].z, alle[^1].z));
    }

    [Fact]
    public void Breiterer_Streifen_enthaelt_den_schmalen()
    {
        var punkte = Streifen.Stuetzpunkte(_weg);
        var schmal = Streifen.Kacheln(punkte, 1).ToHashSet();
        var breit = Streifen.Kacheln(punkte, 5).ToHashSet();
        Assert.True(schmal.IsProperSubsetOf(breit));
    }

    [Fact]
    public void Lange_Geraden_bekommen_Stuetzpunkte_und_die_Enden_bleiben()
    {
        var punkte = Streifen.Stuetzpunkte([(52.5, 13.0), (52.5, 13.3)]);   // rund 20 km ohne Zwischenpunkt
        Assert.Equal((52.5, 13.0), punkte[0]);
        Assert.Equal((52.5, 13.3), punkte[^1]);
        for (int i = 1; i < punkte.Count; i++)
            Assert.InRange(NavGeo.Haversine(punkte[i - 1].lat, punkte[i - 1].lon, punkte[i].lat, punkte[i].lon), 0, 500);
    }

    [Fact]
    public void Leerer_Weg_und_einzelner_Punkt()
    {
        Assert.Empty(Streifen.Stuetzpunkte([]));
        Assert.Empty(Streifen.Kacheln([], 3));
        Assert.Single(Streifen.Stuetzpunkte([(52.5, 13.4)]));
        Assert.NotEmpty(Streifen.Kacheln([(52.5, 13.4)], 1));
    }
}
