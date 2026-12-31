using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Die Routen im Konto (Gegenstück: djangoCode/core/test_routen.py) und die gemeinsame Liste.</summary>
public class RoutenDienstTests
{
    private static readonly DateOnly Tag = new(2026, 12, 31);
    private static readonly ServerRoute VomTag = new(7, Tag, new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero), "", "Haría", 5200, 4000);
    private static readonly ServerRoute Alt = new(3, null, new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero), "Alt", "", 900, 0);

    private sealed class Attrappe(HttpStatusCode status, string text) : HttpMessageHandler
    {
        public readonly List<(string Anfrage, string? Ausweis, string Inhalt)> Anfragen = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken abbruch)
        {
            Anfragen.Add(($"{a.Method} {a.RequestUri!.PathAndQuery}", a.Headers.Authorization?.ToString(),
                a.Content == null ? "" : await a.Content.ReadAsStringAsync(abbruch)));
            return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }

    private static (RoutenDienst Dienst, Attrappe Server) Aufbau(string text, HttpStatusCode status = HttpStatusCode.OK, string? token = "abc")
    {
        var server = new Attrappe(status, text);
        return (new RoutenDienst("http://server", () => token, server), server);
    }

    [Fact]
    public async Task Senden_schickt_die_Route_so_wie_der_Server_sie_liest()
    {
        var (dienst, server) = Aufbau("{\"ok\": true}");
        var eintrag = new RoutenEintrag { Name = "Runde", Ort = "Arrecife", Meter = 20.4, GehzeitS = 14 };
        Assert.True(await dienst.SendenAsync(Tag, eintrag, [new SpurPunkt(100, 28.5, -13.5), new SpurPunkt(200, 28.25, -13.25, true)]));
        Assert.Equal(("PUT /navi/routen/2026-12-31.json", "Token abc",
            "{\"name\":\"Runde\",\"ort\":\"Arrecife\",\"meter\":20,\"dauer_s\":14,\"punkte\":[[100,28.5,-13.5],[200,28.25,-13.25,1]]}"),
            server.Anfragen.Single());
    }

    [Fact]
    public async Task Eine_zu_lange_Route_wird_ausgeduennt_und_behaelt_die_Fahrten()
    {
        var (dienst, server) = Aufbau("{\"ok\": true}");
        var punkte = Enumerable.Range(0, 45_000).Select(i => new SpurPunkt(i, 28, -13, i == 1000)).ToList();
        Assert.True(await dienst.SendenAsync(Tag, new RoutenEintrag(), punkte));
        using var doc = JsonDocument.Parse(server.Anfragen.Single().Inhalt);
        var gesendet = doc.RootElement.GetProperty("punkte").EnumerateArray().ToList();
        Assert.Equal(15_001, gesendet.Count);   // jeder dritte und der Punkt nach der Fahrt
        Assert.Equal(1000, Assert.Single(gesendet, p => p.GetArrayLength() == 4)[0].GetInt32());
    }

    [Fact]
    public async Task Ohne_Anmeldung_geht_nichts_hinaus()
    {
        var (dienst, server) = Aufbau("{}", token: null);
        Assert.Null(await dienst.ListeAsync());
        Assert.False(await dienst.SendenAsync(Tag, new RoutenEintrag(), [new SpurPunkt(100, 28, -13)]));
        Assert.False(await dienst.LoeschenAsync(Tag));
        Assert.Empty(server.Anfragen);
    }

    [Fact]
    public async Task Liest_die_Liste_mit_und_ohne_Tag()
    {
        var (dienst, _) = Aufbau("""
            {"routen": [
              {"id": 7, "tag": "2026-12-31", "zeitpunkt": "2026-12-31T12:00:00+00:00", "name": "", "ort": "Haría", "meter": 5200, "dauer_s": 4000},
              {"id": 3, "tag": null, "zeitpunkt": "2026-07-01T12:00:00+00:00", "name": "Alt", "ort": "", "meter": 900, "dauer_s": 0}]}
            """);
        Assert.Equal(new[] { VomTag, Alt }, await dienst.ListeAsync());
    }

    [Fact]
    public async Task Jede_Route_hat_ihre_Adresse()
    {
        var (dienst, server) = Aufbau("{\"punkte\": [[100, 28.5, -13.5], [200, 28.25, -13.25, 1]]}");
        Assert.Equal(new[] { new SpurPunkt(100, 28.5, -13.5), new SpurPunkt(200, 28.25, -13.25, true) }, await dienst.PunkteAsync(VomTag));
        await dienst.PunkteAsync(Alt);
        await dienst.LoeschenAsync(Alt);
        await dienst.LoeschenAsync(Tag);
        await dienst.AllesLoeschenAsync();
        Assert.Equal(new[]
        {
            "GET /navi/routen/2026-12-31.json", "GET /navi/routen/alt/3.json", "DELETE /navi/routen/alt/3.json",
            "DELETE /navi/routen/2026-12-31.json", "DELETE /navi/routen.json",
        }, server.Anfragen.Select(a => a.Anfrage));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, true)]    // lag dort nicht mehr
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.BadGateway, false)]
    public async Task Loeschen_gilt_nur_wenn_der_Server_es_bestaetigt(HttpStatusCode status, bool erledigt)
    {
        var (dienst, _) = Aufbau("", status);
        Assert.Equal(erledigt, await dienst.LoeschenAsync(Tag));
        Assert.Null(await dienst.ListeAsync());
    }

    [Theory]
    [InlineData("<html>Bitte im Hotel-WLAN anmelden</html>")]
    [InlineData("{}")]
    [InlineData("{\"routen\": [{\"id\": 7}]}")]
    public async Task Eine_unlesbare_Antwort_ist_keine_leere_Liste(string text)
        => Assert.Null(await Aufbau(text).Dienst.ListeAsync());

    // ---- RoutenZeile ----

    private static (DateOnly, RoutenEintrag) Hier(int tag, double meter, string? gesendet = null)
        => (new DateOnly(2026, 12, tag), new RoutenEintrag { Name = "Hier", Meter = meter, Gesendet = gesendet });

    [Fact]
    public void Ein_Tag_auf_Geraet_und_Konto_steht_einmal_in_der_Liste()
    {
        var zeile = Assert.Single(RoutenZeile.Zusammen([Hier(31, 5300)], [VomTag]));
        Assert.Equal(("Hier", 5300.0, true, false), (zeile.Name, zeile.Meter, zeile.ImKonto, zeile.NurImKonto));
    }

    [Fact]
    public void Neueste_zuerst_auch_wenn_eine_Route_nur_im_Konto_liegt()
    {
        var zeilen = RoutenZeile.Zusammen([Hier(28, 4000, "x"), Hier(30, 0)], [Alt, VomTag]);
        Assert.Equal(new[] { "2026-12-31", "2026-12-28", "alt_3" }, zeilen.Select(z => z.Schluessel));   // am 30. nur ein Punkt
        Assert.Equal(new[] { true, false, true }, zeilen.Select(z => z.NurImKonto));
        Assert.All(zeilen, z => Assert.True(z.ImKonto));
    }

    [Fact]
    public void Ohne_Antwort_vom_Server_stehen_die_eigenen_Routen_da()
        => Assert.False(Assert.Single(RoutenZeile.Zusammen([Hier(31, 5300)], null)).ImKonto);
}
