using Xunit;

namespace WalkHop.Tests;

/// <summary>Stück vom Ende der Route bis zum Ziel, zu dem kein Weg führt (Ankunftsradius 25 m, abseits ab 50 m).</summary>
public class ZielwegTests
{
    private static Zielweg Ab(double meter)
    {
        var z = new Zielweg();
        z.Neu(meter);
        return z;
    }

    private static bool Beginnt(Zielweg z, double rest, double abstand, double direkt) => z.Beginnt(rest, abstand, direkt, 25, 50);

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(20, false, false)]
    [InlineData(35, true, false)]    // Haus neben der Straße: Linie ja, Ankunft wie bisher am Weg
    [InlineData(50, true, false)]
    [InlineData(300, true, true)]
    public void Luecke_entscheidet_ueber_Linie_und_Ankunft(double meter, bool sichtbar, bool weiter)
    {
        var z = Ab(meter);
        Assert.Equal(sichtbar, z.Sichtbar);
        Assert.Equal(weiter, z.Weiter);
    }

    [Theory]
    [InlineData(400, 5, 500, false)]   // noch auf der Route
    [InlineData(20, 5, 310, true)]     // am Ende der Route
    [InlineData(0, 120, 380, false)]   // abseits, aber weiter weg als das Ende der Route
    [InlineData(200, 80, 240, true)]   // querfeldein abgekürzt, schon näher am Ziel
    public void Beginnt_am_Ende_der_Route_oder_beim_Abkuerzen(double rest, double abstand, double direkt, bool erwartet)
    {
        var z = Ab(300);
        Assert.Equal(erwartet, Beginnt(z, rest, abstand, direkt));
        Assert.Equal(erwartet, z.Laeuft);
    }

    [Fact]
    public void Beginnt_nur_einmal()
    {
        var z = Ab(300);
        Assert.True(Beginnt(z, 10, 5, 300));
        Assert.False(Beginnt(z, 10, 5, 290));
        Assert.True(z.Laeuft);
    }

    [Fact]
    public void Kleine_Luecke_beginnt_nie()
        => Assert.False(Beginnt(Ab(40), 0, 5, 40));

    [Fact]
    public void Annaehern_rechnet_nicht_neu_Entfernen_schon()
    {
        var z = Ab(300);
        Assert.False(z.Entfernt(9999));   // noch auf der Route: Dort entscheidet der Abstand zur Route
        Beginnt(z, 10, 5, 300);
        foreach (var m in new double[] { 300, 240, 260, 180 }) Assert.False(z.Entfernt(m));
        Assert.False(z.Entfernt(180 + Zielweg.SpielraumMeter));
        Assert.True(z.Entfernt(181 + Zielweg.SpielraumMeter));
    }

    [Fact]
    public void Offene_Strecke_erst_die_Luecke_dann_die_Luftlinie()
    {
        var z = Ab(300);
        Assert.Equal(300, z.Offen(2000));
        Beginnt(z, 10, 5, 300);
        Assert.Equal(120, z.Offen(120));
        Assert.Equal(0, Ab(40).Offen(2000));
    }

    [Fact]
    public void Neue_Route_und_Aus_setzen_zurueck()
    {
        var z = Ab(300);
        Beginnt(z, 10, 5, 300);
        z.Neu(300);
        Assert.False(z.Laeuft);
        z.Aus();
        Assert.False(z.Sichtbar);
        Assert.Equal(0, z.Luecke);
    }

    [Fact]
    public void Ein_Kilometer_dauert_15_Minuten()
        => Assert.Equal(15, Zielweg.Minuten(1000), 6);
}
