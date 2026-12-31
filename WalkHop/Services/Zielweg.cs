namespace WalkHop;

/// <summary>Letztes Stück vom Ende der Route bis zum eigentlichen Ziel, zu dem der Router keinen Weg kennt (gepunktete
/// Linie). Gegenstück zu <see cref="Anmarsch"/> am Anfang der Route. Ohne diese Klasse endete die Navigation mit „Ziel
/// erreicht" am letzten Weg, auch wenn das Ziel noch weit entfernt lag (Edgar, 31.12.2026).</summary>
public sealed class Zielweg
{
    /// <summary>Kürzere Lücken sind Karten- und GPS-Ungenauigkeit und bekommen keine Linie.</summary>
    public const double NahMeter = 20;
    /// <summary>Erst ab hier zählt das Ziel selbst als Ankunft. Darunter (Haus neben der Straße) endet die Navigation wie
    /// bisher am Weg; sonst liefe sie nach dem Parken weiter.</summary>
    public const double WeiterMeter = 50;
    /// <summary>So weit darf man sich vom kleinsten bisherigen Abstand zum Ziel wieder entfernen.</summary>
    public const double SpielraumMeter = 50;
    /// <summary>Tempo abseits der Wege, etwas langsamer als auf dem Weg. Angenommen, nicht gemessen.</summary>
    private const double KmProStunde = 4;

    private double _kleinster;

    /// <summary>Luftlinie vom Ende der Route bis zum Ziel in Metern.</summary>
    public double Luecke { get; private set; }

    /// <summary>Lücke groß genug für die gepunktete Linie?</summary>
    public bool Sichtbar => Luecke > NahMeter;

    /// <summary>Geht die Navigation hinter dem Ende der Route weiter?</summary>
    public bool Weiter => Luecke > WeiterMeter;

    /// <summary>Schon auf dem Stück ohne Weg?</summary>
    public bool Laeuft { get; private set; }

    /// <summary>Neue Route; <paramref name="luecke"/> = Meter von ihrem Ende bis zum Ziel.</summary>
    public void Neu(double luecke)
    {
        Luecke = luecke;
        Laeuft = false;
    }

    public void Aus() => Neu(0);

    /// <summary>Neuer Standort: True genau dann, wenn hier das Stück ohne Weg beginnt. Auf der Route an ihrem Ende; abseits
    /// der Route, sobald man näher am Ziel ist als ihr Ende (abgekürzt).</summary>
    public bool Beginnt(double rest, double abstand, double direkt, double radius, double schwelleMeter)
    {
        if (!Weiter || Laeuft) return false;
        bool dort = NaviLogik.IstAbseitsRoute(abstand, schwelleMeter) ? direkt < Luecke : rest < radius;
        if (!dort) return false;
        Laeuft = true;
        _kleinster = direkt;
        return true;
    }

    /// <summary>Neuer Standort, <paramref name="direkt"/> Meter vom Ziel. True = man entfernt sich → neu rechnen.</summary>
    public bool Entfernt(double direkt)
    {
        if (!Laeuft) return false;
        _kleinster = Math.Min(_kleinster, direkt);
        return direkt > _kleinster + SpielraumMeter;
    }

    /// <summary>Meter ohne Weg, die noch vor einem liegen.</summary>
    public double Offen(double direkt) => Laeuft ? direkt : Zaehlt(Luecke);

    /// <summary>Anteil der Lücke, der zur Strecke zählt: ganz oder gar nicht (<see cref="WeiterMeter"/>).</summary>
    public static double Zaehlt(double luecke) => luecke > WeiterMeter ? luecke : 0;

    public static double Minuten(double meter) => meter / 1000 / KmProStunde * 60;
}
