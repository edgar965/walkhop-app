using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Ein Fehler, den kein catch behandelt, beendet nur die eine Aktion und wird gemeldet (Edgar, 31.12.2026).</summary>
[Collection("Meldung")]
public sealed class SicherheitsnetzTests : IDisposable
{
    private static readonly bool _vorDemFenster;

    // Statisch, weil sich das Netz nicht wieder entschärfen lässt: So läuft das vor dem ersten Test.
    static SicherheitsnetzTests()
    {
        _vorDemFenster = Sicherheitsnetz.Fangen(new Kaputt("NetzTest.VorDemFenster"));
        Sicherheitsnetz.Scharfstellen();
    }

    private readonly List<string> _fehler = new(), _notizen = new();

    // Andere Testklassen melden nebenher; gezählt wird nur, was von hier kommt.
    public SicherheitsnetzTests()
    {
        Meldung.Protokollierer = (k, _) => { if (k.Contains("NetzTest")) _fehler.Add(k); };
        Meldung.Notierer = (k, t) => { if (t.StartsWith("NetzTest")) _notizen.Add($"{k} {t}"); };
    }

    public void Dispose() { Meldung.Protokollierer = null; Meldung.Notierer = null; }

    private static string Liste(string methode) => $"   at System.Linq.Enumerable.First()\n   at WalkHop.{methode}(Object o)";

    private sealed class Kaputt(string methode) : Exception
    {
        public override string? StackTrace => Liste(methode);
    }

    private sealed class Funkloch(string methode) : TaskCanceledException
    {
        public override string? StackTrace => Liste(methode);
    }

    private sealed class MitAufrufliste(string? liste) : Exception
    {
        public override string? StackTrace => liste;
    }

    [Fact]
    public void Vor_dem_ersten_Fenster_faengt_es_nichts() => Assert.False(_vorDemFenster);

    [Fact]
    public void Der_Fehler_kommt_nicht_beim_Aufrufer_an_und_wird_gemeldet()
    {
        Sicherheitsnetz.Geschuetzt(() => throw new Kaputt("NetzTest.Tippen"));
        Assert.Equal(new[] { "Unerwarteter Fehler (NetzTest.Tippen)" }, _fehler);
    }

    [Fact]
    public void Dieselbe_Stelle_meldet_sich_einmal_und_danach_immer_seltener()
    {
        for (int i = 0; i < 8; i++) Assert.True(Sicherheitsnetz.Fangen(new Kaputt("NetzTest.Zeitgeber")));
        Assert.Single(_fehler);
        Assert.Equal(new[]
        {
            "AUFGEFANGEN NetzTest.Zeitgeber: Kaputt zum 2. Mal",
            "AUFGEFANGEN NetzTest.Zeitgeber: Kaputt zum 4. Mal",
            "AUFGEFANGEN NetzTest.Zeitgeber: Kaputt zum 8. Mal",
        }, _notizen);
    }

    [Fact]
    public void Ein_Funkloch_steht_nur_im_Protokoll()
    {
        Assert.True(Sicherheitsnetz.Fangen(new Funkloch("NetzTest.Laden")));
        Assert.Empty(_fehler);
        Assert.Equal(new[] { "NETZ NetzTest.Laden: keine Verbindung (Funkloch)" }, _notizen);
    }

    [Fact]
    public void Speichermangel_beendet_die_App_weiterhin()
        => Assert.Throws<OutOfMemoryException>(() => Sicherheitsnetz.Geschuetzt(() => throw new OutOfMemoryException()));

    [Theory]
    [InlineData("   at WalkHop.UebersichtPage.FotoBetrachten(Foto f) in A:\\WalkHop\\App\\x.cs:line 12", "UebersichtPage.FotoBetrachten")]
    [InlineData("  at WalkHop.MainPage.OnStart (System.Object o) [0x00012] in <4f>:0", "MainPage.OnStart")]
    [InlineData("   at WalkHop.UebersichtPage.<BetrachterZu>d__12.MoveNext()", "UebersichtPage.BetrachterZu")]
    [InlineData("   at WalkHop.MainPage.<>c__DisplayClass5_0.<GpsNeu>b__1()", "MainPage.GpsNeu")]
    [InlineData("   at WalkHop.Sicherheitsnetz.Geschuetzt(Action arbeit)\n   at WalkHop.MainPage.Tick()", "MainPage.Tick")]
    [InlineData("   at WalkHop.GeschuetzterKontext.<>c__DisplayClass2_0.<Post>b__1()\n   at WalkHop.Auth.Neu()", "Auth.Neu")]
    [InlineData("   at System.Linq.Enumerable.First()", "unbekannte Stelle")]
    [InlineData(null, "unbekannte Stelle")]
    public void Stelle_nennt_die_oberste_eigene_Methode(string? aufrufliste, string erwartet)
        => Assert.Equal(erwartet, Sicherheitsnetz.Stelle(new MitAufrufliste(aufrufliste)));

    // ---- GeschuetzterKontext ----

    private sealed class Sofort : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => d(state);
        public override void Send(SendOrPostCallback d, object? state) => d(state);
    }

    [Fact]
    public void Ein_Fehler_in_async_void_landet_im_Netz()
    {
        var vorher = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new GeschuetzterKontext(new Sofort()));
        try { Klick(); }
        finally { SynchronizationContext.SetSynchronizationContext(vorher); }
        Assert.Equal(new[] { "Unerwarteter Fehler (NetzTest.Klick)" }, _fehler);

        static async void Klick()
        {
            await Task.CompletedTask;
            throw new Kaputt("NetzTest.Klick");
        }
    }

    [Fact]
    public void Wer_auf_das_Ergebnis_wartet_bekommt_den_Fehler_selbst()
    {
        var kontext = new GeschuetzterKontext(new Sofort());
        Assert.Throws<Kaputt>(() => kontext.Send(_ => throw new Kaputt("NetzTest.Senden"), null));
        Assert.Empty(_fehler);
    }

    [Fact]
    public void Der_Kontext_reicht_den_Zustand_durch_und_bleibt_dieselbe_Instanz()
    {
        var kontext = new GeschuetzterKontext(new Sofort());
        object? gesehen = null;
        kontext.Post(s => gesehen = s, "Zustand");
        Assert.Equal("Zustand", gesehen);
        Assert.Same(kontext, kontext.CreateCopy());
    }
}
