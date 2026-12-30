using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Welche GPS-Messungen zum gegangenen Weg zählen. Gelaufen wird auf Lanzarote nach Norden, eine Messung je
/// Sekunde.</summary>
public class WegSammlerTests
{
    private const double GradJeMeter = 1 / 111_195.0;
    private const double Gehen = 1.4, Auto = 60 / 3.6;

    private readonly WegSammler _sammler = new();
    private readonly List<SpurPunkt> _weg = new();
    private long _zeit = 1_800_000_000;
    private double _m;   // Meter nördlich des Starts

    private void Bewegen(int sekunden, double tempo, double genauigkeit = 5)
    {
        for (int i = 0; i < sekunden; i++)
        {
            _zeit++;
            _m += tempo;
            Messen(_m, genauigkeit);
        }
    }

    private void Messen(double m, double genauigkeit = 5)
    {
        if (_sammler.Neu(28.96 + m * GradJeMeter, -13.55, genauigkeit, _zeit) is { } p) _weg.Add(p);
    }

    private double Meter(SpurPunkt p) => (p.Lat - 28.96) / GradJeMeter;

    [Fact]
    public void Ein_Spaziergang_gibt_alle_zwanzig_Meter_einen_Punkt()
    {
        Bewegen(600, Gehen);   // 840 m
        Assert.InRange(_weg.Count, 36, 42);
        Assert.All(_weg.Zip(_weg.Skip(1)), p => Assert.InRange(Meter(p.Second) - Meter(p.First), 19.9, 22));
        Assert.DoesNotContain(_weg, p => p.NachFahrt);
    }

    [Fact]
    public void Zittern_im_Stand_gibt_nur_einen_Punkt()
    {
        var zufall = new Random(7);
        for (int i = 0; i < 1800; i++) { _zeit++; Messen(zufall.NextDouble() * 12); }
        Assert.Single(_weg);
    }

    [Fact]
    public void Ungenaue_Messungen_zaehlen_nicht()
    {
        Bewegen(600, Gehen, genauigkeit: 45);
        Assert.Empty(_weg);
    }

    [Fact]
    public void Eine_Autofahrt_wird_nicht_gesammelt_und_der_naechste_Punkt_zeigt_die_Luecke_an()
    {
        Bewegen(600, Gehen);
        double ende = _m;
        Bewegen(900, Auto);   // 15 km
        double ausgestiegen = _m;
        Bewegen(600, Gehen);

        var danach = _weg.Where(p => Meter(p) > ende + 400).ToList();   // die ersten Sekunden Anfahren dürfen noch zählen
        Assert.All(danach, p => Assert.True(Meter(p) >= ausgestiegen, $"Punkt mitten in der Fahrt bei {Meter(p):0} m"));
        Assert.True(danach[0].NachFahrt);
        Assert.Single(_weg, p => p.NachFahrt);
    }

    [Fact]
    public void Eine_rote_Ampel_beendet_die_Fahrt_nicht()
    {
        Bewegen(120, Auto);
        Bewegen(90, 0);
        Bewegen(120, Auto);
        Assert.Empty(_weg);
    }

    [Fact]
    public void Ein_GPS_Ausreisser_ist_keine_Autofahrt()
    {
        Bewegen(300, Gehen);
        for (int i = 0; i < 12; i++) { _zeit++; Messen(_m + 400); }   // 12 s lang 400 m daneben
        Bewegen(300, Gehen);
        Assert.DoesNotContain(_weg, p => p.NachFahrt);
        Assert.InRange(_weg.Count, 30, 42);
    }

    [Fact]
    public void Ein_Sprung_an_den_richtigen_Ort_ist_keine_Autofahrt()
    {
        Bewegen(300, Gehen);
        _m += 500;
        Bewegen(300, Gehen);
        Assert.DoesNotContain(_weg, p => p.NachFahrt);
        Assert.InRange(Meter(_weg[^1]), _m - 25, _m);
    }

    [Fact]
    public void War_die_App_waehrend_der_Fahrt_zu_zaehlt_die_Luecke_als_Fahrt()
    {
        Bewegen(300, Gehen);
        _zeit += 1200;
        _m += 20_000;   // 20 km in 20 Minuten
        Bewegen(400, Gehen);
        Assert.Single(_weg, p => p.NachFahrt);
    }

    [Fact]
    public void Alte_und_doppelte_Messungen_aendern_nichts()
    {
        Bewegen(300, Gehen);
        int anzahl = _weg.Count;
        _zeit -= 100;
        Messen(_m + 5000);
        Assert.Equal(anzahl, _weg.Count);
    }
}
