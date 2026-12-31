using Xunit;

namespace WalkHop.Tests;

/// <summary>Hellere und dunklere Töne für die alternative Route und den Rand der gewanderten Route.</summary>
public class FarbtonTests
{
    [Fact]
    public void Heller_mischt_mit_Weiss() => Assert.Equal("#83b0ee", Farbton.Heller("#1d6fe0", 0.45));

    [Fact]
    public void Dunkler_mischt_mit_Schwarz() => Assert.Equal("#8a700c", Farbton.Dunkler("#facc15", 0.45));

    [Theory]
    [InlineData(0, "#1d6fe0")]
    [InlineData(1, "#ffffff")]
    [InlineData(-1, "#1d6fe0")]
    [InlineData(2, "#ffffff")]
    public void Anteil_bleibt_zwischen_Farbe_und_Weiss(double anteil, string erwartet)
        => Assert.Equal(erwartet, Farbton.Heller("#1d6fe0", anteil));
}
