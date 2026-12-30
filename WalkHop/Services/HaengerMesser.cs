namespace WalkHop;

internal enum Stillstand { Keiner, Beginnt, Dauert, Vorbei }

/// <summary>Rechenteil der <see cref="HaengerWache"/>: Aus „beantwortet oder nicht" je Takt wird Beginn, Zwischenstand
/// und Ende eines Stillstands. Ohne Uhr und ohne MAUI, damit prüfbar.</summary>
internal sealed class HaengerMesser(long jetzt)
{
    /// <summary>Ab hier gilt die App als hängend. iOS beendet sie beim Start nach rund 20 s, beim Wechsel in den oder
    /// aus dem Hintergrund nach 10 s (Absturzberichte vom 30.12.2026); bis dahin muss der Bericht draußen sein.</summary>
    internal const long AbMs = 3_000;
    private const long ZwischenstandMs = 5_000;

    // Liegt zwischen zwei Takten viel mehr als der Abstand, hatte iOS die ganze App angehalten. Das ist kein Hänger.
    private const long AngehaltenAbMs = 4_000;

    private long _offenSeit = jetzt, _letzterTakt = jetzt, _naechsteMeldung = AbMs;

    /// <param name="jetzt">Uhrzeit in ms.</param>
    /// <param name="antwort">Wann der Hauptfaden den letzten Ruf beantwortet hat, null = noch gar nicht.</param>
    internal (Stillstand Art, long Ms) Takt(long jetzt, long? antwort)
    {
        long luecke = jetzt - _letzterTakt;
        _letzterTakt = jetzt;
        if (luecke > AngehaltenAbMs) _offenSeit += luecke;

        if (antwort is { } a)
        {
            bool gemeldet = _naechsteMeldung > AbMs;
            long dauer = Math.Max(0, a - _offenSeit);
            _offenSeit = jetzt;   // der nächste Ruf geht jetzt hinaus
            _naechsteMeldung = AbMs;
            return gemeldet ? (Stillstand.Vorbei, dauer) : (Stillstand.Keiner, 0);
        }

        long offen = jetzt - _offenSeit;
        if (offen < _naechsteMeldung) return (Stillstand.Keiner, 0);
        var art = _naechsteMeldung == AbMs ? Stillstand.Beginnt : Stillstand.Dauert;
        _naechsteMeldung = offen + ZwischenstandMs;
        return (art, offen);
    }
}
