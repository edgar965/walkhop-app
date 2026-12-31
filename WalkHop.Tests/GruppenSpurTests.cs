using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Zwischenspeicher, Antworten und Aufrufe der Gruppenspur (Server: core/gruppenspur_views.py).</summary>
public sealed class GruppenSpurTests : IDisposable
{
    private readonly string _pfad = Path.Combine(AppContext.BaseDirectory, "spur_" + Guid.NewGuid().ToString("N") + ".json");

    public void Dispose() { File.Delete(_pfad); File.Delete(_pfad + ".teil"); }

    private static SpurPunkt P(long zeit, bool nachFahrt = false) => new(zeit, 28.96 + zeit * 1e-4, -13.55, nachFahrt);

    // ---- WegVorrat ----

    [Fact]
    public void Ungesendete_Punkte_ueberleben_das_Ende_der_App()
    {
        var vorrat = new WegVorrat(_pfad);
        vorrat.Fuer("abc");
        vorrat.Dazu(P(1));
        vorrat.Dazu(P(2, nachFahrt: true));

        var neu = new WegVorrat(_pfad);
        neu.Fuer("abc");
        Assert.Equal(new[] { P(1), P(2, true) }, neu.Stand().Punkte);
    }

    [Fact]
    public void Punkte_gehen_nie_an_eine_andere_Gruppe()
    {
        var vorrat = new WegVorrat(_pfad);
        vorrat.Fuer("abc");
        vorrat.Dazu(P(1));
        vorrat.OrtSetzen(P(1));
        vorrat.Fuer("xyz");
        Assert.Empty(vorrat.Stand().Punkte);
        Assert.Null(vorrat.Stand().Ort);
        Assert.Empty(new WegVorrat(_pfad).Stand().Punkte);
    }

    [Fact]
    public void Was_waehrend_des_Sendens_dazukommt_bleibt_liegen()
    {
        var vorrat = new WegVorrat(_pfad);
        vorrat.Fuer("abc");
        vorrat.Dazu(P(1));
        vorrat.Dazu(P(2));
        var gesendet = vorrat.Stand().Punkte;
        vorrat.Dazu(P(3));
        vorrat.Bestaetigt("andere", gesendet);
        Assert.Equal(3, vorrat.Stand().Punkte.Length);
        vorrat.Bestaetigt("abc", gesendet);
        Assert.Equal(new[] { P(3) }, vorrat.Stand().Punkte);
    }

    [Fact]
    public void Im_langen_Funkloch_fallen_die_aeltesten_Punkte_weg_die_Autofahrt_bleibt_vermerkt()
    {
        var vorrat = new WegVorrat(_pfad);
        vorrat.Fuer("abc");
        vorrat.Dazu(P(1, nachFahrt: true));
        for (int i = 2; i <= WegVorrat.MaxPunkte + 50; i++) vorrat.Dazu(P(i));
        var punkte = vorrat.Stand().Punkte;
        Assert.Equal(WegVorrat.MaxPunkte, punkte.Length);
        Assert.Equal(P(51, true), punkte[0]);
        Assert.Single(punkte, p => p.NachFahrt);
    }

    [Fact]
    public void Eine_kaputte_Datei_haelt_die_App_nicht_auf()
    {
        File.WriteAllText(_pfad, "{\"Code\":\"abc\",\"Punk");
        var vorrat = new WegVorrat(_pfad);
        vorrat.Fuer("abc");
        vorrat.Dazu(P(1));
        Assert.Single(new WegVorrat(_pfad).Stand().Punkte);
    }

    // ---- SpurStand ----

    [Fact]
    public void Der_Weg_wird_an_der_Autofahrt_getrennt()
    {
        var stand = SpurStand.Lesen("""
            {"fassung": 7, "ersteller": true, "groesse": 12, "mitglieder": [
              {"id": 3, "name": "Anna", "ich": false, "ort": [500, 28.5, -13.5],
               "weg": [[100, 28.1, -13.1], [200, 28.2, -13.2], [400, 28.4, -13.4, 1], [500, 28.5, -13.5]]},
              {"id": 4, "name": "Bert", "ich": true, "ort": null, "weg": []}]}
            """)!;
        Assert.Equal((7L, true, 2, 12), (stand.Fassung, stand.Ersteller, stand.Personen.Count, stand.Groesse));
        Assert.Equal(new[] { 2, 2 }, stand.Personen[0].Weg.Select(t => t.Count));
        Assert.Equal(new SpurPunkt(500, 28.5, -13.5), stand.Personen[0].Ort);
        Assert.Null(stand.Personen[1].Ort);
        Assert.Empty(stand.Personen[1].Weg);
    }

    [Fact]
    public void Ein_Server_ohne_Gruppengroesse_bleibt_lesbar()
        => Assert.Null(SpurStand.Lesen("{\"fassung\": 7, \"ersteller\": true, \"mitglieder\": []}")!.Groesse);

    [Fact]
    public void Nur_die_Fassung_heisst_nichts_Neues() => Assert.Null(SpurStand.Lesen("{\"fassung\": 7}"));

    [Theory]
    [InlineData(-30, "alter_jetzt", 0)]
    [InlineData(119, "alter_jetzt", 0)]
    [InlineData(120, "alter_min", 2)]
    [InlineData(3599, "alter_min", 59)]
    [InlineData(3600, "alter_std", 1)]
    [InlineData(47 * 3600, "alter_std", 47)]
    [InlineData(48 * 3600, "alter_tage", 2)]
    public void Alter_in_Worten(long sekunden, string schluessel, long zahl)
        => Assert.Equal((schluessel, zahl), SpurStand.Alter(1000, 1000 + sekunden));

    // ---- SpurDienst ----

    private sealed class Attrappe(HttpStatusCode status, string text, string art = "application/json") : HttpMessageHandler
    {
        public readonly List<(string Methode, string Adresse, string? Schluessel, string Inhalt)> Anfragen = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken abbruch)
        {
            Anfragen.Add((a.Method.Method, a.RequestUri!.PathAndQuery,
                a.Headers.TryGetValues("X-Gruppen-Schluessel", out var s) ? s.Single() : null,
                a.Content == null ? "" : await a.Content.ReadAsStringAsync(abbruch)));
            return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, art) };
        }
    }

    [Fact]
    public async Task Senden_schickt_Punkte_und_Ort_so_wie_der_Server_sie_liest()
    {
        var server = new Attrappe(HttpStatusCode.OK, "{\"gespeichert\": 2}");
        var dienst = new SpurDienst("http://server", server);
        var ergebnis = await dienst.SendenAsync("abc", "geheim",
            new[] { new SpurPunkt(100, 28.5, -13.5), new SpurPunkt(200, 28.25, -13.25, true) }, new SpurPunkt(300, 28, -13));
        Assert.Equal(SpurErgebnis.Ok, ergebnis);
        Assert.Equal(("POST", "/navi/gruppe/abc/spur.json", "geheim",
            "{\"punkte\":[[100,28.5,-13.5],[200,28.25,-13.25,1]],\"ort\":[300,28,-13]}"), server.Anfragen.Single());
    }

    [Fact]
    public async Task Der_Schluessel_steht_nie_in_der_Adresse()
    {
        var server = new Attrappe(HttpStatusCode.OK, "{\"fassung\": 3}");
        var dienst = new SpurDienst("http://server", server);
        Assert.Equal((SpurErgebnis.Ok, (SpurStand?)null), await dienst.LesenAsync("abc", "geheim", 3));
        await dienst.WegLoeschenAsync("abc", "geheim");
        await dienst.UmbenennenAsync("abc", "geheim", "Anna");
        await dienst.GroesseSetzenAsync("abc", "geheim", 12);
        await dienst.EntfernenAsync("abc", "geheim", 12);
        await dienst.VerlassenAsync("abc", "geheim");
        Assert.Equal(new[]
        {
            "GET /navi/gruppe/abc/spur.json?fassung=3", "DELETE /navi/gruppe/abc/spur.json", "POST /navi/gruppe/abc/mitglied.json",
            "POST /navi/gruppe/abc/groesse.json",
            "DELETE /navi/gruppe/abc/mitglied.json?id=12", "DELETE /navi/gruppe/abc/mitglied.json",
        }, server.Anfragen.Select(a => $"{a.Methode} {a.Adresse}"));
        Assert.All(server.Anfragen, a => Assert.Equal("geheim", a.Schluessel));
    }

    [Theory]
    [InlineData(403, "application/json", SpurErgebnis.KeinMitglied)]
    [InlineData(403, "text/html", SpurErgebnis.Spaeter)]    // Sperrseite eines fremden Netzes wirft niemanden aus der Gruppe
    [InlineData(409, "application/json", SpurErgebnis.Voll)]
    [InlineData(404, "text/html", SpurErgebnis.Spaeter)]    // Server noch ohne Gruppenspur
    [InlineData(429, "application/json", SpurErgebnis.Spaeter)]
    [InlineData(502, "text/html", SpurErgebnis.Spaeter)]
    public async Task Fehlerantworten(int status, string art, SpurErgebnis erwartet)
    {
        var dienst = new SpurDienst("http://server", new Attrappe((HttpStatusCode)status, "{}", art));
        Assert.Equal(erwartet, (await dienst.BeitretenAsync("abc", "Anna", 10)).Ergebnis);
    }

    [Fact]
    public async Task Eine_unlesbare_Antwort_wird_spaeter_wiederholt()
    {
        var dienst = new SpurDienst("http://server", new Attrappe(HttpStatusCode.OK, "<html>Anmeldung im Hotel-WLAN</html>", "text/html"));
        Assert.Equal((SpurErgebnis.Spaeter, ""), await dienst.BeitretenAsync("abc", "Anna", 10));
        Assert.Equal(SpurErgebnis.Spaeter, (await dienst.LesenAsync("abc", "k", 0)).Ergebnis);
    }
}
