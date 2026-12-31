using Xunit;

namespace WalkHop.Tests;

/// <summary>Ganze Länder stehen am Ende der Liste, außer man steht in einem Land ohne eigene Region.</summary>
public class RegionenfolgeTests
{
    private static readonly KartenRegion[] _alle =
    {
        new("land-cz", "Tschechien", "", 12.09, 48.55, 18.86, 51.06) { IstLand = true },
        new("land-at", "Österreich", "", 9.53, 46.37, 17.17, 49.03) { IstLand = true },
        new("nord", "Weit im Norden", "", 8.0, 53.5, 11.0, 55.0),
        new("by-ober", "Oberbayern", "", 10.7, 47.35, 13.2, 49.1),
    };

    private static string Folge(double lat, double lon) =>
        string.Join(" ", Regionenfolge.Sortiert(_alle, lat, lon).Select(r => r.Id));

    [Fact]
    public void Laender_stehen_am_Ende() => Assert.Equal("nord by-ober land-cz land-at", Folge(52.5, 13.4));   // Berlin

    /// <summary>München liegt auch im Rechteck von Österreich.</summary>
    [Fact]
    public void Ein_Land_ruecht_nicht_vor_wenn_eine_Region_passt() =>
        Assert.Equal("by-ober nord land-at land-cz", Folge(48.14, 11.58));

    [Fact]
    public void Ohne_passende_Region_steht_das_Land_vorn() =>
        Assert.StartsWith("land-at ", Folge(47.27, 11.40));   // Innsbruck
}
