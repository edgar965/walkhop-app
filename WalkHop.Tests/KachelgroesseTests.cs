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

    /// <summary>Frankreich hat 35.949 Kacheln: Die Rechnung darf nicht in int überlaufen, sobald es mehr werden.</summary>
    [Fact]
    public void Grosse_Gebiete_laufen_nicht_ueber() =>
        Assert.Equal(100000L * 33 * 1024, Kachelgroesse.Bytes(100000, 12));
}
