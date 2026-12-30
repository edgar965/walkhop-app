using Xunit;

namespace WalkHop.Tests;

/// <summary>Gepunktete Strecke vom Standort bis zum Anfang der Route. Gemeldeter Fall (30.12.2026): Die Route begann
/// 1074 m neben dem Standort, die App hielt das für „abseits der Route" und rechnete fortlaufend neu.</summary>
public class AnmarschTests
{
    private static Anmarsch Ab(double meter)
    {
        var a = new Anmarsch();
        a.Neu(meter);
        return a;
    }

    [Fact]
    public void Route_beginnt_am_Standort_kein_Anmarsch()
    {
        var a = Ab(12);
        Assert.False(a.Laeuft);
        Assert.False(a.Entfernt(500));   // ohne Anmarsch entscheidet NaviLogik.IstAbseitsRoute
    }

    [Fact]
    public void Annaehern_an_ferne_Route_rechnet_nicht_neu()
    {
        var a = Ab(1074);
        foreach (var m in new double[] { 1074, 900, 640, 655, 300, 90 }) Assert.False(a.Entfernt(m));
        Assert.True(a.Laeuft);
    }

    [Fact]
    public void Auf_der_Route_angekommen_endet_der_Anmarsch()
    {
        var a = Ab(400);
        Assert.False(a.Entfernt(Anmarsch.NahMeter));
        Assert.False(a.Laeuft);
    }

    [Fact]
    public void Wer_sich_wieder_entfernt_bekommt_eine_neue_Route()
    {
        var a = Ab(400);
        Assert.False(a.Entfernt(200));
        Assert.False(a.Entfernt(200 + Anmarsch.SpielraumMeter));
        Assert.True(a.Entfernt(201 + Anmarsch.SpielraumMeter));
    }

    [Fact]
    public void Aus_beendet_den_Anmarsch()
    {
        var a = Ab(400);
        a.Aus();
        Assert.False(a.Laeuft);
        Assert.False(a.Entfernt(9999));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(119, true)]
    [InlineData(120, false)]
    [InlineData(3600, false)]
    public void Letzter_Fix_gilt_zwei_Minuten(int sekunden, bool gilt)
        => Assert.Equal(gilt, GpsFilter.NochGueltig(TimeSpan.FromSeconds(sekunden)));
}
