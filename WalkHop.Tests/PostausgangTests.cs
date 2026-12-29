using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Absturzberichte bleiben auf dem Handy, bis der Server sie bestätigt hat (Edgar, 29.12.2026).</summary>
public sealed class PostausgangTests : IDisposable
{
    private readonly string _ordner = Path.Combine(AppContext.BaseDirectory, "postausgang_" + Guid.NewGuid().ToString("N"));
    private readonly Postausgang _ausgang;

    public PostausgangTests() => _ausgang = new Postausgang(_ordner);

    public void Dispose() { if (Directory.Exists(_ordner)) Directory.Delete(_ordner, true); }

    private static Func<string, string, Task<Zustellung>> Server(Zustellung antwort, List<string> gesehen) =>
        (art, text) => { gesehen.Add($"{art}:{text}"); return Task.FromResult(antwort); };

    [Fact]
    public async Task Ohne_Netz_bleibt_der_Absturz_liegen_und_geht_beim_naechsten_Mal_raus()
    {
        Assert.True(_ausgang.Ablegen(Postausgang.ArtAbsturz, "boom"));
        var gesehen = new List<string>();

        Assert.Equal(Zustellung.KeinNetz, await _ausgang.LeerenAsync(Server(Zustellung.KeinNetz, gesehen)));
        Assert.Equal(1, _ausgang.Abstuerze);

        // Neues Objekt = App neu gestartet
        var nachNeustart = new Postausgang(_ordner);
        Assert.Equal(Zustellung.Angekommen, await nachNeustart.LeerenAsync(Server(Zustellung.Angekommen, gesehen)));
        Assert.Empty(nachNeustart.Offene());
        Assert.Equal(new[] { "absturz:boom", "absturz:boom" }, gesehen);
    }

    [Fact]
    public async Task Abstuerze_gehen_vor_Protokollen_raus()
    {
        _ausgang.Ablegen(Postausgang.ArtProtokoll, "log");
        _ausgang.Ablegen(Postausgang.ArtAbsturz, "boom");
        var gesehen = new List<string>();
        await _ausgang.LeerenAsync(Server(Zustellung.Angekommen, gesehen));
        Assert.Equal(new[] { "absturz:boom", "protokoll:log" }, gesehen);
    }

    [Fact]
    public async Task Ohne_Netz_endet_der_Durchgang_beim_ersten_Bericht()
    {
        _ausgang.Ablegen(Postausgang.ArtAbsturz, "a");
        _ausgang.Ablegen(Postausgang.ArtProtokoll, "b");
        var gesehen = new List<string>();
        await _ausgang.LeerenAsync(Server(Zustellung.KeinNetz, gesehen));
        Assert.Single(gesehen);
        Assert.Equal(2, _ausgang.Offene().Count);
    }

    [Fact]
    public async Task Ein_abgelehnter_Bericht_haelt_die_anderen_nicht_auf()
    {
        _ausgang.Ablegen(Postausgang.ArtAbsturz, "schlecht");
        _ausgang.Ablegen(Postausgang.ArtProtokoll, "gut");
        var ergebnis = await _ausgang.LeerenAsync((_, text) =>
            Task.FromResult(text == "schlecht" ? Zustellung.Abgelehnt : Zustellung.Angekommen));
        Assert.Equal(Zustellung.Abgelehnt, ergebnis);
        Assert.Equal("schlecht", File.ReadAllText(Assert.Single(_ausgang.Offene())));
    }

    [Fact]
    public async Task Zwei_Durchgaenge_zugleich_senden_nichts_doppelt()
    {
        _ausgang.Ablegen(Postausgang.ArtAbsturz, "boom");
        int gesendet = 0;
        async Task<Zustellung> Langsam(string art, string text)
        { gesendet++; await Task.Delay(50); return Zustellung.Angekommen; }
        await Task.WhenAll(_ausgang.LeerenAsync(Langsam), _ausgang.LeerenAsync(Langsam));
        Assert.Equal(1, gesendet);
    }

    [Fact]
    public void Uebernehmen_verschiebt_die_Datei()
    {
        Directory.CreateDirectory(_ordner);
        string log = Path.Combine(_ordner, "walkhop.log");
        File.WriteAllText(log, "zeile");
        Assert.True(_ausgang.Uebernehmen(Postausgang.ArtProtokoll, log));
        Assert.False(File.Exists(log));
        Assert.Equal("zeile", File.ReadAllText(Assert.Single(_ausgang.Offene())));
        Assert.False(_ausgang.Uebernehmen(Postausgang.ArtProtokoll, log));   // nichts mehr da
    }

    [Fact]
    public void Zu_viele_Protokolle_verdraengen_keinen_Absturz()
    {
        _ausgang.Ablegen(Postausgang.ArtAbsturz, "boom");
        for (int i = 0; i < Postausgang.MaxJeArt + 3; i++) _ausgang.Ablegen(Postausgang.ArtProtokoll, "log " + i);
        Assert.Equal(1, _ausgang.Abstuerze);
        Assert.Equal(Postausgang.MaxJeArt + 1, _ausgang.Offene().Count);
    }
}
