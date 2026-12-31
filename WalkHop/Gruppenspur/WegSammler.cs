namespace WalkHop;

/// <summary>Wählt aus den GPS-Messungen die Punkte des gegangenen Weges aus. Der Server behält nur die letzten 5 km:
/// Das Zittern im Stand oder eine Autofahrt würden die Wanderung sonst daraus verdrängen (Edgar, 30.12.2026).
///
/// Die Werte sind festgelegt, nicht gemessen. MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public sealed class WegSammler
{
    public const double MaxUngenauM = 30;
    public const double MinAbstandM = 20;       // wie MIN_ABSTAND_M auf dem Server; dichtere Punkte wirft er weg
    public const double FahrtMs = 40 / 3.6;     // schneller geht es nur mit einem Fahrzeug
    public const int FensterS = 10;             // das Tempo gilt zwischen Messungen mit mindestens diesem Abstand
    public const int SicheresFensterS = 60;     // so lange hält kein GPS-Ausreißer Autotempo vor
    public const int FahrtNachlaufS = 180;      // eine rote Ampel beendet die Fahrt nicht

    private readonly record struct Messung(long Zeit, double Lat, double Lon);

    private readonly double _minAbstandM;
    private Messung? _davor, _basis;            // Anfang des vorigen und des laufenden Fensters
    private SpurPunkt? _letzter;
    private bool _verdacht, _tempoBekannt, _nachFahrt;
    private long _fahrtBis;

    /// <param name="minAbstandM">Abstand der Wegpunkte; die Vorgabe gilt für die Gruppenspur.</param>
    public WegSammler(double minAbstandM = MinAbstandM) => _minAbstandM = minAbstandM;

    /// <summary>True während einer Fahrt und bis <see cref="FahrtNachlaufS"/> danach.</summary>
    public bool Faehrt(long zeit) => zeit < _fahrtBis;

    /// <summary>Verarbeitet eine Messung. Liefert den neuen Wegpunkt oder null, wenn sie nichts beiträgt.</summary>
    public SpurPunkt? Neu(double lat, double lon, double genauigkeit, long zeit)
    {
        if (genauigkeit > MaxUngenauM) return null;
        if (_basis is not { } basis) { _basis = new Messung(zeit, lat, lon); return null; }
        if (zeit <= basis.Zeit) return null;
        var jetzt = new Messung(zeit, lat, lon);
        if (zeit - basis.Zeit >= FensterS) FensterSchliessen(basis, jetzt);
        // Ohne bekanntes Tempo könnte der erste Punkt schon mitten in einer Fahrt liegen.
        if (!_tempoBekannt || _verdacht || Faehrt(zeit)) return null;
        if (_letzter is { } l && (zeit <= l.Zeit
            || NavGeo.Haversine(l.Lat, l.Lon, lat, lon) < Math.Max(_minAbstandM, genauigkeit))) return null;
        var punkt = new SpurPunkt(zeit, lat, lon, _nachFahrt);
        _nachFahrt = false;
        _letzter = punkt;
        return punkt;
    }

    // Ein einzelnes schnelles Fenster ist nur ein Verdacht: Springt das GPS, sieht das genauso aus. Als Fahrt zählt es,
    // wenn auch das vorige Fenster schnell war und beide zusammen eine Strecke ergeben. Ein Ausreißer hin und zurück
    // ergibt keine, ein Sprung auf den richtigen Ort nur ein schnelles Fenster.
    private void FensterSchliessen(Messung basis, Messung jetzt)
    {
        bool schnell = Tempo(basis, jetzt) > FahrtMs;
        bool fahrt = schnell && (jetzt.Zeit - basis.Zeit >= SicheresFensterS || Faehrt(jetzt.Zeit)
            || (_verdacht && _davor is { } davor && Tempo(davor, jetzt) > FahrtMs));
        if (fahrt)
        {
            _fahrtBis = jetzt.Zeit + FahrtNachlaufS;
            _nachFahrt = true;
            _letzter = null;
        }
        _verdacht = schnell && !fahrt;
        _tempoBekannt = true;
        _davor = basis;
        _basis = jetzt;
    }

    private static double Tempo(Messung a, Messung b)
        => NavGeo.Haversine(a.Lat, a.Lon, b.Lat, b.Lon) / (b.Zeit - a.Zeit);
}
