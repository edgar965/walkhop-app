using WalkHop;
using Xunit;

public class KachelgroesseTests
{
    [Theory]
    [InlineData(12, 33)]
    [InlineData(13, 33)]
    [InlineData(14, 26)]
    [InlineData(15, 20)]
    [InlineData(16, 13)]
    public void Feinere_Stufen_haben_kleinere_Kacheln(int maxZoom, int kb) =>
        Assert.Equal(1000L * kb * 1024, Kachelgroesse.Bytes(1000, maxZoom));

    /// <summary>Sonst stünde bei einer Tour die feinere Stufe mit weniger MB da als die gröbere.</summary>
    [Fact]
    public void Jede_Stufe_mehr_braucht_mehr_Platz()
    {
        long bis15 = 80 * Kachelgroesse.JeKachel(15) + 20 * Kachelgroesse.JeKachel(14);
        Assert.True(bis15 + 30 * Kachelgroesse.JeKachel(16) > bis15);
        Assert.All(Enumerable.Range(10, 8), z => Assert.True(Kachelgroesse.JeKachel(z) >= Kachelgroesse.JeKachel(z + 1)));
    }

    /// <summary>Frankreich hat 35.949 Kacheln: Die Rechnung darf nicht in int überlaufen, sobald es mehr werden.</summary>
    [Fact]
    public void Grosse_Gebiete_laufen_nicht_ueber() =>
        Assert.Equal(100000L * 33 * 1024, Kachelgroesse.Bytes(100000, 12));
}
