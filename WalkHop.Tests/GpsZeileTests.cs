using Xunit;

namespace WalkHop.Tests;

/// <summary><c>gps_track.jsonl</c> aus älteren App-Fassungen muss lesbar bleiben.</summary>
public class GpsZeileTests
{
    private const string Alt = "{\"t\":\"2026-12-31T09:15:07Z\",\"lat\":28.9612,\"lon\":-13.5503,\"acc\":5}";
    private static readonly DateTimeOffset Neun = new(2026, 12, 31, 9, 0, 0, TimeSpan.Zero);

    private static List<GpsZeile> Lesen(string text, DateTimeOffset ab) => GpsZeile.Lesen(new StringReader(text), ab).ToList();

    [Fact]
    public void Liest_eine_Zeile_wieder_ein()
    {
        var m = Assert.Single(Lesen(Alt, Neun));
        Assert.Equal(new GpsZeile(Neun.AddSeconds(907), 28.9612, -13.5503, 5), m);
    }

    [Fact]
    public void Uebergeht_Aelteres_und_beschaedigte_Zeilen()
    {
        string gestern = Alt.Replace("12-31T", "12-30T");
        string halb = Alt[..45];
        string ohneOrt = "{\"t\":\"2026-12-31T10:00:00Z\"}";
        Assert.Single(Lesen(string.Join('\n', gestern, "", "Unsinn", halb, ohneOrt, Alt, halb), Neun));
    }
}
