using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Eine Route als Datei: Format auf dem Gerät, Zerlegung in Linien, Länge und Gehzeit, GPX zum Teilen.</summary>
public class RoutenDateiTests
{
    private const double GradJeMeter = 1 / 111_195.0;
    private static readonly long Neun = new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    // Punkt auf Lanzarote, so viele Meter nördlich des Starts und so viele Sekunden nach neun.
    private static SpurPunkt P(int sekunde, double meter, bool nachFahrt = false)
        => new(Neun + sekunde, 28.96 + meter * GradJeMeter, -13.55, nachFahrt);

    private static T AufDeutsch<T>(Func<T> arbeit)
    {
        var vorher = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try { return arbeit(); }
        finally { CultureInfo.CurrentCulture = vorher; }
    }

    // ---- RoutenDatei ----

    [Fact]
    public void Schreibt_Punkt_statt_Komma_und_sechs_Nachkommastellen()
    {
        var punkte = new[] { new SpurPunkt(1798707907, 28.96123456, -13.5503), new SpurPunkt(1798707914, 28.9613, -13.55, true) };
        Assert.Equal("1798707907,28.961235,-13.5503\n1798707914,28.9613,-13.55,1\n", AufDeutsch(() => RoutenDatei.Schreiben(punkte)));
    }

    [Fact]
    public void Liest_wieder_was_es_schreibt()
    {
        var punkte = new[] { new SpurPunkt(1798707907, 28.961235, -13.5503), new SpurPunkt(1798707914, -28.9613, 13.55, true) };
        Assert.Equal(punkte, AufDeutsch(() => RoutenDatei.Lesen(RoutenDatei.Schreiben(punkte))));
    }

    [Theory]
    [InlineData("Unsinn\n")]
    [InlineData("1798707907,28.96\n")]
    [InlineData("1798707907,98.96,-13.55\n")]                          // keine Breite
    [InlineData("1798707907,28.96,-13.55,2\n")]
    [InlineData("1798707907,28.96,-13.5")]                             // beim Schreiben abgebrochen
    [InlineData("17981798707907,28.96,-13.55\n")]                      // abgebrochen, danach ging es weiter
    [InlineData("1798707900,28.961798707907,28.96,-13.55\n")]
    public void Uebergeht_beschaedigte_Zeilen(string kaputt)
        => Assert.Equal(new[] { new SpurPunkt(1798707000, 28.95, -13.55) }, RoutenDatei.Lesen("1798707000,28.95,-13.55\n" + kaputt));

    // ---- Wegteile ----

    [Fact]
    public void Ein_Sprung_und_eine_Autofahrt_trennen_die_Linie()
    {
        var teile = Wegteile.Teilen(new[] { P(0, 0), P(7, 10), P(100, 159), P(200, 311), P(207, 321), P(214, 331, true) });
        Assert.Equal(new[] { 3, 2, 1 }, teile.Select(t => t.Count));
    }

    [Fact]
    public void Ohne_Punkte_gibt_es_keine_Linie() => Assert.Empty(Wegteile.Teilen([]));

    [Fact]
    public void Pausen_zaehlen_zur_Laenge_aber_nicht_zur_Gehzeit()
    {
        var weg = Enumerable.Range(0, 10).Select(i => P(i * 7, i * 10)).Append(P(63 + 600, 100));
        var (meter, gehzeit) = Wegteile.Messen(Wegteile.Teilen(weg));
        Assert.Equal(100, meter, 0.1);
        Assert.Equal(63, gehzeit);
    }

    [Fact]
    public void Was_zwischen_zwei_Linien_liegt_zaehlt_nicht()
    {
        var (meter, gehzeit) = Wegteile.Messen(Wegteile.Teilen(new[] { P(0, 0), P(7, 10), P(300, 5000, true), P(307, 5010) }));
        Assert.Equal(20, meter, 0.1);
        Assert.Equal(14, gehzeit);
    }

    [Fact]
    public void Alte_Aufnahmen_ohne_Zeiten_haben_eine_Laenge_aber_keine_Gehzeit()
    {
        var (meter, gehzeit) = Wegteile.Messen(Wegteile.Teilen(new[] { P(0, 0), P(0, 10), P(0, 20) }));
        Assert.Equal(20, meter, 0.1);
        Assert.Equal(0, gehzeit);
    }

    // ---- GpxText ----

    private static readonly XNamespace Gpx = "http://www.topografix.com/GPX/1/1";

    [Fact]
    public void Gpx_enthaelt_Name_Linien_und_Zeiten()
    {
        var teile = new List<List<SpurPunkt>>
        {
            new() { new(Neun, 28.9612, -13.5503), new(Neun + 7, 28.9613, -13.5503) },
            new() { new(Neun, 28.97, -13.55), new(Neun, 28.9701, -13.55) },   // alte Aufnahme: alle dieselbe Zeit
        };
        var weg = XDocument.Parse(AufDeutsch(() => GpxText.Schreiben("Haría <Nord> & zurück", teile))).Root!.Element(Gpx + "trk")!;
        Assert.Equal("Haría <Nord> & zurück", weg.Element(Gpx + "name")!.Value);
        var linien = weg.Elements(Gpx + "trkseg").ToList();
        Assert.Equal(new[] { 2, 2 }, linien.Select(l => l.Elements(Gpx + "trkpt").Count()));
        var erster = linien[0].Elements(Gpx + "trkpt").First();
        Assert.Equal(("28.9612", "-13.5503"), (erster.Attribute("lat")!.Value, erster.Attribute("lon")!.Value));
        Assert.Equal(new[] { "2026-12-31T09:00:00Z", "2026-12-31T09:00:07Z" }, linien[0].Descendants(Gpx + "time").Select(z => z.Value));
        Assert.Empty(linien[1].Descendants(Gpx + "time"));
    }
}
