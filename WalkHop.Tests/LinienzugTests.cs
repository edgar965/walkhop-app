using Xunit;

namespace WalkHop.Tests;

/// <summary>Ausgedünnte Tour-Linien: höchstens ein Bildpunkt neben dem Weg, weit weg wenige Punkte, nah alle.</summary>
public class LinienzugTests
{
    // Gewundener Weg, 1000 Einheiten je Punkt nach Osten, bis 400 nach Norden und Süden.
    private static List<(double x, double y)> Weg(int punkte = 337)
        => Enumerable.Range(0, punkte).Select(i => (i * 1000.0, 400 * Math.Sin(i * 0.7) + 90 * Math.Sin(i * 2.3))).ToList();

    private static double GroessteAbweichung(List<(double x, double y)> weg, List<(double x, double y)> linie)
        => weg.Max(p => Enumerable.Range(1, linie.Count - 1).Min(i => Linienzug.Abstand(p, linie[i - 1], linie[i])));

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(300)]
    [InlineData(5000)]
    public void Linie_weicht_hoechstens_um_die_Toleranz_ab(double toleranz)
    {
        var weg = Weg();
        var linie = Linienzug.Vereinfachen(weg, toleranz);
        Assert.True(GroessteAbweichung(weg, linie) <= toleranz + 1e-6);
        Assert.Equal(weg[0], linie[0]);
        Assert.Equal(weg[^1], linie[^1]);
    }

    [Fact]
    public void Jeder_n_te_Punkt_haette_die_Pruefung_nicht_bestanden()   // Gegenprobe: so wurde bis 31.12.2026 gezeichnet
    {
        var weg = Weg();
        var duenn = weg.Where((_, i) => i % 10 == 0 || i == weg.Count - 1).ToList();
        Assert.True(GroessteAbweichung(weg, duenn) > 300);
    }

    [Fact]
    public void Weit_weg_wenige_Punkte_nah_alle()
    {
        var weg = Weg();
        Assert.Equal(2, Linienzug.Vereinfachen(weg, 5000).Count);
        Assert.Equal(weg.Count, Linienzug.Vereinfachen(weg, 0.01).Count);
    }

    [Fact]
    public void Rundweg_bleibt_ein_Rundweg()   // Anfang und Ende auf demselben Punkt
    {
        List<(double x, double y)> rund = [(0, 0), (1000, 0), (1000, 1000), (0, 1000), (0, 0)];
        Assert.Equal(rund, Linienzug.Vereinfachen(rund, 100));
    }

    [Fact]
    public void Kurze_Linien_und_gleiche_Punkte_gehen_durch()
    {
        Assert.Empty(Linienzug.Vereinfachen([], 10));
        Assert.Equal(2, Linienzug.Vereinfachen([(1, 1), (1, 1)], 10).Count);
        Assert.Equal(2, Linienzug.Vereinfachen([(1, 1), (1, 1), (1, 1)], 10).Count);
    }

    [Theory]
    [InlineData(1.0, 0)]
    [InlineData(1.99, 0)]
    [InlineData(2.0, 1)]
    [InlineData(611.5, 9)]
    [InlineData(0.01, -1)]
    [InlineData(1e9, 15)]
    [InlineData(0.0, 6)]
    [InlineData(double.NaN, 6)]
    public void Stufe_folgt_der_Aufloesung(double aufloesung, int stufe) => Assert.Equal(stufe, Linienzug.Stufe(aufloesung));

    [Theory]
    [InlineData(0.6)]
    [InlineData(38.2)]
    [InlineData(4891.0)]
    public void Toleranz_ist_hoechstens_ein_Bildpunkt(double aufloesung)
        => Assert.InRange(Linienzug.Toleranz(Linienzug.Stufe(aufloesung)), aufloesung / 2, aufloesung);
}
