namespace WalkHop;

/// <summary>Strecke vom Standort bis zum Anfang der Route, für die der Router keinen Weg kennt (gepunktete Linie).
/// Dort ist man zwangsläufig „abseits der Route". Neu zu rechnen brächte immer dieselbe Route; erst wer sich wieder
/// entfernt, braucht eine neue. Anlass (Protokoll vom 30.12.2026): Route begann 1074 m weiter, die App rechnete
/// fortlaufend neu.</summary>
public sealed class Anmarsch
{
    /// <summary>Näher an der Route zählt als „auf dem Weg": etwa GPS-Ungenauigkeit plus Straßenbreite.</summary>
    public const double NahMeter = 20;
    /// <summary>So weit darf man sich vom kleinsten bisherigen Abstand wieder entfernen.</summary>
    public const double SpielraumMeter = 50;

    private double _kleinster;

    /// <summary>Noch unterwegs zum Anfang der Route?</summary>
    public bool Laeuft { get; private set; }

    /// <summary>Neue Route; <paramref name="abstand"/> = Meter vom Startpunkt der Anfrage bis zum Anfang der Route.</summary>
    public void Neu(double abstand)
    {
        Laeuft = abstand > NahMeter;
        _kleinster = abstand;
    }

    public void Aus() => Laeuft = false;

    /// <summary>Neuer Standort, <paramref name="abstand"/> Meter neben der Route. True = man entfernt sich → neu rechnen.</summary>
    public bool Entfernt(double abstand)
    {
        if (!Laeuft) return false;
        if (abstand <= NahMeter) { Laeuft = false; return false; }
        _kleinster = Math.Min(_kleinster, abstand);
        return abstand > _kleinster + SpielraumMeter;
    }
}
