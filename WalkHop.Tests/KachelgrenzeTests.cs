using Xunit;

namespace WalkHop.Tests;

/// <summary>Tagesgrenze für Kartenbilder: zählt über Neustarts hinweg und beginnt am nächsten Tag von vorn.</summary>
public class KachelgrenzeTests
{
    private string _stand = "";
    private DateTime _jetzt = new(2026, 12, 31, 23, 50, 0);

    private Kachelgrenze Neu(int jeTag = 3) => new(() => _stand, s => _stand = s, () => _jetzt, jeTag);

    [Fact]
    public void Zaehlt_bis_zur_Grenze_auch_ueber_einen_Neustart()
    {
        var g = Neu();
        Assert.False(g.Erreicht);
        g.Zaehlen();
        g.Zaehlen();
        Assert.False(g.Erreicht);
        g = Neu();
        Assert.Equal(2, g.HeuteGeladen);
        g.Zaehlen();
        Assert.True(g.Erreicht);
    }

    [Fact]
    public void Am_naechsten_Tag_geht_es_weiter()
    {
        var g = Neu(1);
        g.Zaehlen();
        Assert.True(g.Erreicht);
        _jetzt = _jetzt.AddMinutes(20);
        Assert.False(g.Erreicht);
        Assert.Equal(0, g.HeuteGeladen);
        g.Zaehlen();
        Assert.Equal("2027-01-01:1", _stand);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Unsinn")]
    [InlineData("2026-12-31:x")]
    [InlineData("2026-12-31:5:7")]
    public void Kaputter_Stand_zaehlt_als_null(string stand)
    {
        _stand = stand;
        Assert.Equal(0, Neu().HeuteGeladen);
    }
}
