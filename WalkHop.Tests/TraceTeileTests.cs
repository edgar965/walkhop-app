using WalkHop;
using Xunit;

namespace WalkHop.Tests;

public class TraceTeileTests
{
    // Tour genau nach Norden, ein Punkt je 0,01° (rund 1.112 m), 0 bis 6.
    private static readonly List<(double lat, double lon)> Tour =
        Enumerable.Range(0, 7).Select(i => (52.0 + i * 0.01, 13.0)).ToList();

    private static RouteErgebnis Teil(double von, double bis, params (int index, int typ)[] manoever)
    {
        var p = new List<(double lat, double lon)>();
        for (double x = von; x <= bis + 1e-9; x += 0.5) p.Add((52.0 + x * 0.01, 13.0));
        double km = (bis - von) * 1.112;
        return new(p, km, km * 12, manoever.Select(m => new Manoever($"m{m.typ}", 0, 0, m.index, m.typ)).ToList());
    }

    [Fact]
    public void GanzeTour_BleibtUnveraendert()
    {
        var ganz = Teil(0, 6, (0, 1), (12, 4));
        Assert.Same(ganz, TraceTeile.Verbinden(ganz, [], Tour));
    }

    [Fact]
    public void ZweiTeile_WerdenMitLueckeVerbunden()
    {
        var erg = TraceTeile.Verbinden(Teil(0, 2, (0, 1), (4, 4)), [Teil(4, 6, (0, 1), (2, 10), (4, 4))], Tour);

        Assert.Equal(Tour[0], erg.Punkte[0]);
        Assert.Equal(Tour[6].lat, erg.Punkte[^1].lat, 6);
        Assert.Contains(Tour[3], erg.Punkte);                       // Lücke aus der Tour gefüllt
        Assert.InRange(erg.Km, 6.6, 6.75);
        Assert.InRange(erg.Minuten, 78, 82);
        Assert.Single(erg.Manoever, m => m.Typ == 4);               // „Ziel erreicht“ nur einmal, ganz am Ende
        Assert.Equal(erg.Punkte.Count - 1, erg.Manoever[^1].BeginIndex);
        var rechts = erg.Manoever.Single(m => m.Typ == 10);
        Assert.Equal(52.05, erg.Punkte[rechts.BeginIndex].lat, 6);  // Manöver liegt weiter an seiner Stelle
        for (int i = 1; i < erg.Punkte.Count; i++) Assert.True(erg.Punkte[i].lat >= erg.Punkte[i - 1].lat);
    }

    [Fact]
    public void FehltDasEnde_KommtEsAusDerTour()
    {
        var erg = TraceTeile.Verbinden(Teil(0, 3, (0, 1), (6, 4)), [], Tour);

        Assert.Equal(Tour[6], erg.Punkte[^1]);
        Assert.InRange(erg.Km, 6.6, 6.75);
        Assert.DoesNotContain(erg.Manoever, m => m.Typ == 4);
    }

    [Fact]
    public void FehltDerAnfang_KommtErAusDerTour()
    {
        var erg = TraceTeile.Verbinden(Teil(2, 6, (0, 1), (8, 4)), [], Tour);

        Assert.Equal(Tour[0], erg.Punkte[0]);
        Assert.Equal(52.02, erg.Punkte[erg.Manoever[0].BeginIndex].lat, 6);
        Assert.Equal(erg.Punkte.Count - 1, erg.Manoever[^1].BeginIndex);
    }

    [Fact]
    public void HinUndZurueck_FindetDenRueckweg()
    {
        // Gleicher Weg hin und zurück: Das Ende des ersten Teils liegt neben zwei Tourpunkten (hin und zurück).
        var tour = Tour.Concat(Tour.AsEnumerable().Reverse().Skip(1)).ToList();
        var hin = Teil(0, 6, (0, 1));
        var zurueck = Teil(0, 2, (0, 1));
        zurueck.Punkte.Reverse();
        var erg = TraceTeile.Verbinden(hin, [zurueck], tour);

        Assert.Equal(tour[^1].lat, erg.Punkte[^1].lat, 6);
        Assert.InRange(erg.Km, 13.2, 13.5);
    }
}

public class WegfortschrittTests
{
    [Fact]
    public void StehenAmStart_IstNichtLosgegangen()
    {
        var w = new Wegfortschritt();
        foreach (var e in new double[] { 0, 12, 3, 25, 0 }) w.Melden(e);
        Assert.False(w.Losgegangen);
    }

    [Fact]
    public void Standortsprung_IstNichtLosgegangen_GehenDanachSchon()
    {
        var w = new Wegfortschritt();
        w.Melden(4600);   // alter Standort irgendwo an der Runde
        w.Melden(0);      // erster echter Punkt am Parkplatz
        Assert.False(w.Losgegangen);
        w.Melden(60);
        w.Melden(120);
        Assert.True(w.Losgegangen);
        w.Melden(7100);   // ein späterer Sprung ändert nichts mehr
        Assert.True(w.Losgegangen);
        w.Neu();
        Assert.False(w.Losgegangen);
    }
}
