using System;
using System.Collections.Generic;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Hänger-Wache und Bedienzeilen (Edgar, 30.12.2026: „Wie können wir den Code ändern, so dass du die Hänge
/// auch erkennst?").</summary>
[Collection("Meldung")]
public sealed class HaengerTests
{
    // Ein Takt je Sekunde; antworten sagt, ob der Hauptfaden bis zum Takt geantwortet hat.
    private static List<(long, Stillstand, long)> Lauf(HaengerMesser m, long ab, params bool[] antworten)
    {
        var aus = new List<(long, Stillstand, long)>();
        for (int i = 0; i < antworten.Length; i++)
        {
            long jetzt = ab + (i + 1) * 1000;
            var (art, ms) = m.Takt(jetzt, antworten[i] ? jetzt - 500 : null);
            if (art != Stillstand.Keiner) aus.Add((jetzt - ab, art, ms));
        }
        return aus;
    }

    [Fact]
    public void Wer_antwortet_haengt_nicht()
        => Assert.Empty(Lauf(new HaengerMesser(0), 0, true, true, true, true, true, true));

    [Fact]
    public void Kurzes_Stocken_ist_kein_Haenger()
        => Assert.Empty(Lauf(new HaengerMesser(0), 0, true, false, false, true, true));

    [Fact]
    public void Haenger_wird_nach_drei_Sekunden_gemeldet_dann_im_Abstand_und_am_Ende_mit_Dauer()
        => Assert.Equal(
            new List<(long, Stillstand, long)>
            {
                (3000, Stillstand.Beginnt, 3000), (8000, Stillstand.Dauert, 8000), (10000, Stillstand.Vorbei, 9500),
            },
            Lauf(new HaengerMesser(0), 0, false, false, false, false, false, false, false, false, false, true, true));

    [Fact]
    public void Nach_dem_Ende_zaehlt_der_naechste_Haenger_von_vorn()
    {
        var m = new HaengerMesser(0);
        Lauf(m, 0, false, false, false, true);
        Assert.Equal(new List<(long, Stillstand, long)> { (3000, Stillstand.Beginnt, 3000) }, Lauf(m, 4000, false, false, false));
    }

    [Fact]
    public void Von_iOS_angehaltene_App_gilt_nicht_als_Haenger()
    {
        var m = new HaengerMesser(0);
        Assert.Equal(Stillstand.Keiner, m.Takt(1000, null).Art);
        Assert.Equal(Stillstand.Keiner, m.Takt(3_600_000, null).Art);   // eine Stunde im Hintergrund eingefroren
        Assert.Equal(Stillstand.Keiner, m.Takt(3_601_000, 3_600_900).Art);
    }

    [Fact]
    public void Bedienzeilen_nennen_Seite_und_Ziel_aber_keine_Codes()
    {
        var zeilen = new List<string>();
        Meldung.Notierer = (art, text) => zeilen.Add($"{art} {text}");
        try
        {
            Bedienung.SeiteGeoeffnet("//konto/KontoPage?code=geheim");
            Bedienung.SeiteGeoeffnet("//konto/KontoPage");
            Bedienung.Beruehrt("osm_umkreis", 20);
            Bedienung.Beruehrt("osm_umkreis", 4200);
        }
        finally { Meldung.Notierer = null; }

        Assert.Equal(3, zeilen.Count);
        Assert.Equal("BEDIENUNG Seite konto/KontoPage", zeilen[0]);
        Assert.Equal("BEDIENUNG Finger auf osm_umkreis", zeilen[1]);
        Assert.StartsWith("BEDIENUNG Finger auf osm_umkreis, kam erst nach 4", zeilen[2]);
        Assert.StartsWith("Seite konto/KontoPage, zuletzt Finger auf osm_umkreis vor 0 s", Bedienung.Zuletzt());
    }
}
