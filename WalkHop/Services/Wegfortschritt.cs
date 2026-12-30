namespace WalkHop;

/// <summary>Merkt, ob man auf einem Rundweg schon losgegangen ist. Dort steht man am Start zugleich am Ziel,
/// „Ziel erreicht“ darf also erst nach dem ersten Stück kommen.</summary>
public sealed class Wegfortschritt
{
    // Größere Sätze sind kein Gehen, sondern ein neuer Bezug: Der erste echte GPS-Punkt ersetzt den zuletzt
    // bekannten Standort (Emulator, 30.12.2026: „Ziel erreicht“ 4 s nach dem Start einer 7-km-Runde).
    private const double SprungMeter = 300;
    private const double LosMeter = 100;

    private double? _bezug, _letzter;

    public bool Losgegangen { get; private set; }

    public void Neu() { _bezug = _letzter = null; Losgegangen = false; }

    /// <summary>Neue Position als Strecke seit dem Routenanfang.</summary>
    public void Melden(double entlang)
    {
        if (_letzter is not { } l || Math.Abs(entlang - l) > SprungMeter) _bezug = entlang;
        _letzter = entlang;
        if (Math.Abs(entlang - _bezug!.Value) > LosMeter) Losgegangen = true;
    }
}
