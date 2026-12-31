using System.Text.Json;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Fertige Kartendateien aus /navi/karten.json: welche Stufen es gibt und welche Dateien man dafür braucht.</summary>
public class RegionsKarteTests
{
    private static string Teil(int bis, string url = "https://example.org/x", int sha = 64, long groesse = 100) =>
        $$"""{"bis": {{bis}}, "kacheln": 5, "groesse": {{groesse}}, "sha256": "{{new string('a', sha)}}", "url": "{{url}}"}""";

    private static KartenRegion Region(string karte)
    {
        using var doc = JsonDocument.Parse(
            $$"""{"id": "berlin", "name": "Berlin", "gruppe": "BB", "bbox": [13.0, 52.3, 13.8, 52.7], "karte": {{karte}}}""");
        return KartenRegion.Parse(doc.RootElement)!;
    }

    private static KartenRegion MitTeilen(params string[] teile) =>
        Region($$"""{"stand": "2026-12-30", "teile": [{{string.Join(",", teile)}}]}""");

    [Fact]
    public void Die_Dateien_bestimmen_die_Stufen_zur_Auswahl() =>
        Assert.Equal(new[] { 12, 14, 16, 17 }, MitTeilen(Teil(12), Teil(14), Teil(16), Teil(17)).Stufen);

    [Theory]
    [InlineData(12, new[] { 12 })]
    [InlineData(14, new[] { 12, 14 })]
    [InlineData(15, new[] { 12, 14, 16 })]   // Region früher mit einzelnen Kacheln bis 15 geladen
    [InlineData(17, new[] { 12, 14, 16, 17 })]
    [InlineData(18, new[] { 12, 14, 16, 17 })]
    public void Eine_Stufe_braucht_alle_Dateien_davor(int stufe, int[] erwartet) =>
        Assert.Equal(erwartet, MitTeilen(Teil(12), Teil(14), Teil(16), Teil(17)).Karte!.Bis(stufe).Select(t => t.Bis));

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"stand\": \"2026-12-30\", \"teile\": []}")]
    [InlineData("{\"stand\": \"2026-12-30\", \"teile\": [null]}")]
    public void Ohne_brauchbare_Angaben_bleibt_es_bei_einzelnen_Kacheln(string karte)
    {
        var r = Region(karte);
        Assert.Null(r.Karte);
        Assert.Equal(new[] { 14, 15 }, r.Stufen);
    }

    [Fact]
    public void Eine_kaputte_Datei_verwirft_die_ganze_Karte()
    {
        Assert.Null(MitTeilen(Teil(12), Teil(14, url: "http://example.org/x")).Karte);
        Assert.Null(MitTeilen(Teil(12), Teil(14, sha: 10)).Karte);
        Assert.Null(MitTeilen(Teil(12), Teil(14, groesse: 0)).Karte);
        Assert.Null(MitTeilen(Teil(14), Teil(12)).Karte);   // nicht aufsteigend
    }
}
