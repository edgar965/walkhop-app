using Xunit;

namespace WalkHop.Tests;

public class GruppenCodeTests
{
    [Theory]
    [InlineData("Arrecife", "Arrecife-")]
    [InlineData("San Bartolomé", "San-Bartolome-")]
    [InlineData("Köln", "Koeln-")]
    [InlineData("Weißenfels", "Weissenfels-")]
    [InlineData("Frankfurt (Oder)", "Frankfurt-Oder-")]
    public void Neuer_Code_beginnt_mit_dem_Ort(string ort, string vorsatz)
    {
        var code = GruppenCode.Neu(ort);
        Assert.StartsWith(vorsatz, code);
        Assert.Equal(GruppenCode.ZufallLaenge, code.Length - vorsatz.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("東京")]
    public void Ohne_brauchbaren_Ort_bleibt_der_Zufallsteil(string? ort)
        => Assert.Equal(GruppenCode.ZufallLaenge, GruppenCode.Neu(ort).Length);

    [Theory]
    [InlineData("Las Palmas de Gran Canaria und Umgebung")]
    [InlineData("Llanfairpwllgwyngyllgogerychwyrndrobwllllantysiliogogogoch")]
    public void Langer_Ort_schneidet_den_Zufallsteil_nie_ab(string ort)
    {
        var code = GruppenCode.Neu(ort);
        var sauber = GruppenCode.Saeubern(code);
        Assert.True(sauber.Length <= GruppenCode.MaxLaenge);
        Assert.EndsWith(code[^GruppenCode.ZufallLaenge..], sauber);
    }

    [Fact]
    public void Zwei_Codes_am_selben_Ort_sind_verschieden()
        => Assert.NotEqual(GruppenCode.Neu("Arrecife"), GruppenCode.Neu("Arrecife"));

    [Theory]
    [InlineData("Arrecife-4k7mq2xp")]
    [InlineData("arrecife 4k7mq2xp")]
    [InlineData("  ARRECIFE4K7MQ2XP ")]
    public void Jede_Schreibweise_meint_dieselbe_Gruppe(string eingabe)
        => Assert.Equal("arrecife4k7mq2xp", GruppenCode.Saeubern(eingabe));

    [Theory]
    [InlineData(" San Bartolome 4k7mq2xp ", "San-Bartolome-4k7mq2xp")]
    [InlineData("k7mq2xpa", "k7mq2xpa")]
    [InlineData("--/%", "")]
    public void Lesbar_behaelt_Schreibweise(string eingabe, string erwartet)
        => Assert.Equal(erwartet, GruppenCode.Lesbar(eingabe));

    private const string Liste = """
        [["Tías","town",0,28.95431,-13.65292],["San Bartolomé","town",0,29.0017,-13.61391],
         ["Tahíche","village",1,29.01362,-13.54306],["Puerto del Carmen","suburb",3,28.92044,-13.65068],
         ["Playa Blanca","suburb",3,28.86319,-13.8299],["Playa Blanca","restaurant",5,28.86172,-13.8312],
         ["Baja","bay",2,28.8640,-13.8300]]
        """;

    [Theory]
    [InlineData(28.9200, -13.6600, "Tías")]            // Stadt vor dem näheren Ortsteil
    [InlineData(29.0100, -13.5400, "Tahíche")]         // Dorf, San Bartolomé liegt über 5 km weg
    [InlineData(28.8640, -13.8290, "Playa Blanca")]    // nur ein Ortsteil da: der zählt, die Bucht nicht
    [InlineData(29.2400, -13.5000, null)]              // nichts im Umkreis
    public void Groesster_Ort_im_Umkreis(double lat, double lon, string? erwartet)
        => Assert.Equal(erwartet, OfflineOrte.Groesster(new[] { Liste }, lat, lon, 5));
}
