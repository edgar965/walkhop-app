using Xunit;

namespace WalkHop.Tests;

/// <summary>Die Spur des Tages: Lücken trennen Linien, statt den Weg zu löschen, und um Mitternacht beginnt sie neu.</summary>
public class TagesspurTests
{
    private const double GradJeMeter = 1 / 111_195.0;
    private const double Gehen = 1.4, Auto = 60 / 3.6;
    private static readonly DateOnly Tag = new(2026, 12, 31);

    private readonly List<SpurPunkt> _neu = new();   // was Neu geliefert hat
    private Tagesspur _spur = new();
    private DateTimeOffset _zeit = Ortszeit(Tag, 9);
    private double _m;

    private static DateTimeOffset Ortszeit(DateOnly tag, int stunde) => new(tag.ToDateTime(new TimeOnly(stunde, 0)));

    private void Bewegen(int sekunden, double tempo)
    {
        for (int i = 0; i < sekunden; i++)
        {
            _zeit = _zeit.AddSeconds(1);
            _m += tempo;
            if (_spur.Neu(28.96 + _m * GradJeMeter, -13.55, 5, _zeit) is { } punkt) _neu.Add(punkt);
        }
    }

    [Fact]
    public void Ein_Spaziergang_ist_eine_Linie_mit_Punkten_alle_zehn_Meter()
    {
        Bewegen(600, Gehen);   // 840 m
        var linie = Assert.Single(_spur.Linien(Tag));
        Assert.InRange(linie.Length, 70, 84);
    }

    [Fact]
    public void Ein_Sprung_trennt_die_Linie_und_behaelt_den_Weg_davor()
    {
        Bewegen(600, Gehen);
        _zeit = _zeit.AddMinutes(30);   // kein Empfang, 2 km weiter geht es weiter
        _m += 2000;
        Bewegen(600, Gehen);
        var linien = _spur.Linien(Tag);
        Assert.Equal(2, linien.Count);
        Assert.All(linien, l => Assert.InRange(l.Length, 60, 84));
    }

    [Fact]
    public void Eine_Autofahrt_gehoert_nicht_zum_Weg()
    {
        Bewegen(600, Gehen);
        double start = _m;
        Bewegen(600, Auto);
        double ziel = _m;
        Bewegen(900, Gehen);
        var linien = _spur.Linien(Tag);
        Assert.Equal(2, linien.Count);
        // Bis die Fahrt erkannt ist, vergehen zwei Fenster zu zehn Sekunden.
        Assert.All(linien.SelectMany(l => l), p =>
        {
            double m = (p.Lat - 28.96) / GradJeMeter;
            Assert.False(m > start + 25 * Auto && m < ziel - 1, $"Punkt bei {m:F0} m liegt auf der Fahrt");
        });
    }

    [Fact]
    public void Am_naechsten_Tag_beginnt_der_Weg_neu()
    {
        Bewegen(600, Gehen);
        var morgen = Tag.AddDays(1);
        Assert.Empty(_spur.Linien(morgen));   // schon vor der ersten Messung des neuen Tages
        _zeit = Ortszeit(morgen, 8);
        Bewegen(300, Gehen);
        Assert.Empty(_spur.Linien(Tag));
        Assert.InRange(Assert.Single(_spur.Linien(morgen)).Length, 30, 42);
    }

    [Fact]
    public void Eine_Messung_von_gestern_loescht_nichts()
    {
        Bewegen(600, Gehen);
        int stand = _spur.Stand;
        _spur.Neu(28.96, -13.55, 5, Ortszeit(Tag.AddDays(-1), 20));
        Assert.Equal(stand, _spur.Stand);
        Assert.Single(_spur.Linien(Tag));
    }

    [Fact]
    public void Gemeldet_wird_genau_was_in_der_Spur_steht()
    {
        Bewegen(600, Gehen);
        Assert.Equal(_neu, Assert.Single(_spur.Linien(Tag)));
    }

    [Fact]
    public void Nach_einem_Neustart_geht_derselbe_Weg_weiter()
    {
        Bewegen(600, Gehen);
        _spur = new Tagesspur();
        _spur.Fortsetzen(Tag, _neu.ToList());
        Bewegen(600, Gehen);
        Assert.InRange(Assert.Single(_spur.Linien(Tag)).Length, 140, 168);
    }

    [Fact]
    public void Ein_schon_gespeicherter_Standort_kommt_nicht_doppelt()
    {
        Bewegen(600, Gehen);
        _spur = new Tagesspur();
        _spur.Fortsetzen(Tag, _neu.ToList());
        int stand = _spur.Stand;
        (_zeit, _m) = (Ortszeit(Tag, 9), 0);   // dieselben Messungen noch einmal
        Bewegen(300, Gehen);
        Assert.Equal(stand, _spur.Stand);
    }

    [Fact]
    public void Ein_anderer_Abstand_gilt_ab_jetzt()
    {
        Bewegen(600, Gehen);
        int bisher = _neu.Count;
        _spur.AbstandSetzen(50);
        Bewegen(600, Gehen);
        Assert.Single(_spur.Linien(Tag));
        Assert.InRange(_neu.Count - bisher, 14, 18);
    }

    [Fact]
    public void Geloescht_ist_weg_und_danach_beginnt_ein_neuer_Weg()
    {
        Bewegen(600, Gehen);
        int stand = _spur.Stand;
        _spur.Leeren();
        Assert.Empty(_spur.Linien(Tag));
        Assert.NotEqual(stand, _spur.Stand);   // sonst bliebe die Linie auf der Karte
        Bewegen(300, Gehen);
        Assert.InRange(Assert.Single(_spur.Linien(Tag)).Length, 30, 42);
    }

    [Fact]
    public void Ein_sehr_langer_Weg_verliert_den_Anfang()
    {
        Bewegen(15 * 3600 - 60, 1.4);   // 75 km an einem Tag, 9 Uhr bis kurz vor Mitternacht
        var linie = Assert.Single(_spur.Linien(Tag));
        Assert.InRange(linie.Length, Tagesspur.MaxPunkte * 9 / 10, Tagesspur.MaxPunkte);
        Assert.InRange((linie[^1].Lat - 28.96) / GradJeMeter, _m - 12, _m);
    }
}
