using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Die gelaufenen Routen auf dem Gerät und die Übernahme aus älteren App-Fassungen.</summary>
public sealed class RoutenOrdnerTests : IDisposable
{
    private const double GradJeMeter = 1 / 111_195.0;
    private static readonly DateOnly Tag = new(2026, 12, 31), Vortag = new(2026, 12, 30);

    private readonly string _daten = Path.Combine(AppContext.BaseDirectory, "routen_" + Guid.NewGuid().ToString("N"));
    private readonly RoutenOrdner _ordner;

    public RoutenOrdnerTests()
    {
        Directory.CreateDirectory(_daten);
        _ordner = Neu();
    }

    public void Dispose() => Directory.Delete(_daten, true);

    private string Unter(params string[] teile) => Path.Combine([_daten, .. teile]);

    // Wie nach einem Neustart der App: Die Übersicht kommt wieder aus der Datei.
    private RoutenOrdner Neu() => new(Unter("routen"));

    private static DateTimeOffset Ortszeit(DateOnly tag, int stunde) => new(tag.ToDateTime(new TimeOnly(stunde, 0)));

    private static SpurPunkt P(DateOnly tag, int sekunde, double meter)
        => new(Ortszeit(tag, 9).ToUnixTimeSeconds() + sekunde, 28.96 + meter * GradJeMeter, -13.55);

    private void Laufen(RoutenOrdner ordner, DateOnly tag, int von, int bis)
    {
        for (int i = von; i < bis; i++) ordner.Anhaengen(tag, P(tag, i * 7, i * 10));
    }

    // ---- RoutenOrdner ----

    [Fact]
    public void Ohne_Routen_ist_die_Liste_leer()
    {
        Assert.Empty(_ordner.Liste());
        Assert.Empty(_ordner.Lesen(Tag));
        Assert.False(_ordner.Hat(Tag));
    }

    [Fact]
    public void Die_Liste_zeigt_die_neueste_Route_zuerst_und_misst_nach()
    {
        Laufen(_ordner, Vortag, 0, 6);
        Laufen(_ordner, Tag, 0, 3);
        var liste = _ordner.Liste();
        Assert.Equal(new[] { Tag, Vortag }, liste.Select(r => r.Tag));
        Assert.Equal(20, liste[0].Eintrag.Meter, 0.5);
        Assert.Equal(14, liste[0].Eintrag.GehzeitS);

        Laufen(_ordner, Tag, 3, 11);
        Assert.Equal(100, _ordner.Liste()[0].Eintrag.Meter, 0.5);
        Assert.Equal(11, _ordner.Lesen(Tag).Count);
    }

    [Fact]
    public void Ein_eigener_Name_uebersteht_Neustart_und_Weiterlaufen()
    {
        Laufen(_ordner, Tag, 0, 3);
        _ordner.Aendern(Tag, e => e with { Name = "Küstenweg" });
        var spaeter = Neu();
        Laufen(spaeter, Tag, 3, 6);
        Assert.Equal("Küstenweg", Assert.Single(spaeter.Liste()).Eintrag.Name);
    }

    [Fact]
    public void Eine_beschaedigte_Uebersicht_kostet_nur_die_Namen()
    {
        Laufen(_ordner, Tag, 0, 3);
        _ordner.Aendern(Tag, e => e with { Name = "Küstenweg" });
        File.WriteAllText(Unter("routen", "uebersicht.json"), "{\"2026-12-31\": {\"Na");
        var eintrag = Assert.Single(Neu().Liste()).Eintrag;
        Assert.Null(eintrag.Name);
        Assert.Equal(20, eintrag.Meter, 0.5);
    }

    [Fact]
    public void Nur_auf_dem_Geraet_geloescht_bleibt_nichts_zurueck()
    {
        Laufen(_ordner, Tag, 0, 3);
        _ordner.Loeschen(Tag);
        Assert.False(_ordner.Hat(Tag));
        Assert.Empty(_ordner.AmServerZuLoeschen());
    }

    [Fact]
    public void Lag_die_Route_auf_dem_Server_bleibt_das_Loeschen_dort_vorgemerkt()
    {
        Laufen(_ordner, Tag, 0, 3);
        _ordner.Aendern(Tag, e => e with { Gesendet = e.Fassung });
        _ordner.Loeschen(Tag);
        Assert.Equal(new[] { Tag }, Neu().AmServerZuLoeschen());

        _ordner.AmServerGeloescht(Tag);
        Assert.Empty(Neu().AmServerZuLoeschen());
        Assert.Empty(_ordner.Liste());
    }

    [Fact]
    public void Nach_dem_Loeschen_weitergelaufen_bleibt_der_neue_Weg()
    {
        Laufen(_ordner, Tag, 0, 3);
        _ordner.Aendern(Tag, e => e with { Gesendet = e.Fassung });
        _ordner.Loeschen(Tag);
        Laufen(_ordner, Tag, 3, 6);
        _ordner.AmServerGeloescht(Tag);
        var eintrag = Assert.Single(_ordner.Liste()).Eintrag;
        Assert.False(eintrag.AmServerLoeschen);
        Assert.False(eintrag.AufServer);
        Assert.Equal(20, eintrag.Meter, 0.5);
    }

    [Fact]
    public void Nach_dem_Abmelden_weiss_das_Geraet_nichts_mehr_vom_Server()
    {
        Laufen(_ordner, Vortag, 0, 3);
        Laufen(_ordner, Tag, 0, 3);
        foreach (var tag in new[] { Vortag, Tag }) _ordner.Aendern(tag, e => e with { Gesendet = e.Fassung });
        _ordner.Loeschen(Vortag);
        _ordner.ServerVergessen();
        Assert.Empty(_ordner.AmServerZuLoeschen());
        Assert.False(Assert.Single(_ordner.Liste()).Eintrag.AufServer);
    }

    [Fact]
    public void Die_Fassung_aendert_sich_mit_Weg_Name_und_Ort()
    {
        var e = new RoutenEintrag { Bytes = 96, Name = "A", Ort = "Haría" };
        var andere = new[] { e with { Bytes = 128 }, e with { Name = null }, e with { Ort = null } };
        Assert.All(andere, a => Assert.NotEqual(e.Fassung, a.Fassung));
        Assert.Equal(e.Fassung, (e with { Gesendet = "x", Meter = 5 }).Fassung);
    }

    // ---- RoutenUebernahme ----

    // Zehn Minuten Gehen, eine Messung je Sekunde, im Format bis 31.12.2026.
    private void AltesProtokoll(DateOnly tag) => File.AppendAllLines(Unter("gps_track.jsonl"), Enumerable.Range(0, 600).Select(i =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{\"t\":\"{Ortszeit(tag, 9).UtcDateTime.AddSeconds(i):yyyy-MM-ddTHH:mm:ssZ}\",\"lat\":{28.96 + i * 1.4 * GradJeMeter:F7},\"lon\":-13.55,\"acc\":5}}")));

    private string AlteAufnahme(string name, params double[] meter)
    {
        Directory.CreateDirectory(Unter("aufnahmen", "tracks"));
        string datei = Unter("aufnahmen", "tracks", name);
        var punkte = meter.Select(m => string.Create(CultureInfo.InvariantCulture,
            $"<trkpt lat=\"{28.96 + m * GradJeMeter:F7}\" lon=\"-13.55\"></trkpt>"));
        File.WriteAllText(datei, "<gpx xmlns=\"http://www.topografix.com/GPX/1/1\"><trk><trkseg>" + string.Concat(punkte) + "</trkseg></trk></gpx>");
        return datei;
    }

    private void Uebernehmen() => RoutenUebernahme.Ausfuehren(_daten, _ordner, 10);

    [Fact]
    public void Das_alte_Protokoll_wird_zu_Tagesrouten_und_verschwindet()
    {
        AltesProtokoll(Vortag);
        AltesProtokoll(Tag);
        Uebernehmen();
        var liste = _ordner.Liste();
        Assert.Equal(new[] { Tag, Vortag }, liste.Select(r => r.Tag));
        Assert.All(liste, r => Assert.InRange(r.Eintrag.Meter, 780, 840));
        Assert.False(File.Exists(Unter("gps_track.jsonl")));
    }

    [Fact]
    public void Alte_Aufnahmen_werden_uebernommen_und_auch_die_wartenden_Kopien_geloescht()
    {
        string datei = AlteAufnahme("track-20261230-101500.gpx", 0, 20, 22, 40);
        Directory.CreateDirectory(Unter("aufnahmen", "pending"));
        File.WriteAllText(Unter("aufnahmen", "pending", "track-20261230-101500.json"), "{}");
        File.WriteAllText(Unter("aufnahmen", "pending", "foto-1.json"), "{}");
        Uebernehmen();
        var (tag, eintrag) = Assert.Single(_ordner.Liste());
        Assert.Equal(Vortag, tag);
        Assert.Equal(3, _ordner.Lesen(Vortag).Count);   // 2 m Abstand sind zu dicht
        Assert.Equal(40, eintrag.Meter, 0.5);
        Assert.Equal(0, eintrag.GehzeitS);
        Assert.False(File.Exists(datei));
        Assert.Equal(new[] { "foto-1.json" }, Directory.GetFiles(Unter("aufnahmen", "pending")).Select(Path.GetFileName));
    }

    [Fact]
    public void Eine_unlesbare_Aufnahme_bleibt_liegen_und_haelt_die_anderen_nicht_auf()
    {
        string kaputt = AlteAufnahme("track-20261229-080000.gpx");
        File.WriteAllText(kaputt, "<gpx><trk>");
        AlteAufnahme("track-20261230-101500.gpx", 0, 20);
        Uebernehmen();
        Assert.Equal(Vortag, Assert.Single(_ordner.Liste()).Tag);
        Assert.True(File.Exists(kaputt));
    }

    [Fact]
    public void Das_Protokoll_geht_vor_und_eine_vorhandene_Route_bleibt()
    {
        AltesProtokoll(Vortag);
        AlteAufnahme("track-20261230-101500.gpx", 0, 20, 40);
        AltesProtokoll(Tag);
        Laufen(_ordner, Tag, 0, 3);
        Uebernehmen();
        Assert.True(_ordner.Lesen(Vortag).Count > 60);
        Assert.Equal(3, _ordner.Lesen(Tag).Count);
    }

    [Fact]
    public void Ohne_alte_Dateien_passiert_nichts()
    {
        Uebernehmen();
        Assert.Empty(_ordner.Liste());
    }
}
