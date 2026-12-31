using System.Text.Json;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Offline-Regionen aus /navi/karten.json: Zoomstufen vom Server, sonst 14 und 15.</summary>
public class KartenRegionTests
{
    private static KartenRegion? Lies(string zusatz, string bbox = "[9.53, 46.37, 17.17, 49.03]")
    {
        using var doc = JsonDocument.Parse($$"""{"id": "land-at", "name": "Österreich", "gruppe": "Land", "bbox": {{bbox}}{{zusatz}}}""");
        return KartenRegion.Parse(doc.RootElement);
    }

    [Fact]
    public void Ohne_Stufen_gelten_14_und_15() => Assert.Equal(new[] { 14, 15 }, Lies("")!.Stufen);

    [Fact]
    public void Ganzes_Land_bringt_seine_groebere_Stufe_mit()
    {
        var land = Lies(", \"stufen\": [13]")!;
        Assert.Equal(new[] { 13 }, land.Stufen);
        Assert.Equal("Österreich", land.Name);
        Assert.Equal(46.37, land.MinLat);
    }

    [Theory]
    [InlineData("[13, 12, 13]", new[] { 12, 13 })]          // sortiert, jede einmal
    [InlineData("[3, 13, 22, \"14\", 12.5]", new[] { 13 })] // Unsinn fällt weg
    [InlineData("[]", new[] { 14, 15 })]
    [InlineData("[99]", new[] { 14, 15 })]
    [InlineData("13", new[] { 14, 15 })]
    public void Stufen_sind_nie_leer_und_nie_unsinnig(string stufen, int[] erwartet) =>
        Assert.Equal(erwartet, Lies(", \"stufen\": " + stufen)!.Stufen);

    [Theory]
    [InlineData("[1, 2, 3]")]
    [InlineData("[1, 2, 3, \"4\"]")]
    [InlineData("null")]
    public void Ohne_brauchbare_Grenzen_keine_Region(string bbox) => Assert.Null(Lies("", bbox));
}
