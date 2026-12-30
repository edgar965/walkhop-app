using System.Diagnostics;
using System.Text.Json;

namespace WalkHop;

/// <summary>Wegpunkte, die der Server noch nicht bestätigt hat, samt dem jüngsten Ort. Sie liegen in einer Datei: Im
/// Funkloch läuft die Wanderung weiter, und iOS kann die App jederzeit beenden. Nie werfend, thread-sicher und
/// MAUI-frei.</summary>
public sealed class WegVorrat
{
    /// <summary>Mehr braucht der Server nicht: 5 km bei 20 m Abstand sind 250 Punkte.</summary>
    public const int MaxPunkte = 300;

    private sealed record Inhalt(string Code, List<double[]> Punkte);

    private readonly string _pfad;
    private readonly object _sperre = new();
    private readonly List<SpurPunkt> _punkte = new();
    private string _code = "";
    private SpurPunkt? _ort;

    public WegVorrat(string pfad)
    {
        _pfad = pfad;
        try
        {
            if (!File.Exists(pfad) || JsonSerializer.Deserialize<Inhalt>(File.ReadAllText(pfad)) is not { } i) return;
            _code = i.Code ?? "";
            foreach (var p in i.Punkte ?? new())
                if (p.Length >= 3) _punkte.Add(new SpurPunkt((long)p[0], p[1], p[2], p.Length > 3));
        }
        catch (Exception e) { Debug.WriteLine(e); }   // halbe Datei: von vorn beginnen
    }

    /// <summary>Stellt auf die Gruppe um. Punkte einer anderen Gruppe werden verworfen, nie an diese geschickt.</summary>
    public void Fuer(string code)
    {
        lock (_sperre)
        {
            if (_code == code) return;
            _code = code;
            _punkte.Clear();
            _ort = null;
            Sichern();
        }
    }

    public void Dazu(SpurPunkt punkt)
    {
        lock (_sperre)
        {
            _punkte.Add(punkt);
            while (_punkte.Count > MaxPunkte)
            {
                bool nachFahrt = _punkte[0].NachFahrt;
                _punkte.RemoveAt(0);
                if (nachFahrt) _punkte[0] = _punkte[0] with { NachFahrt = true };   // die Fahrt lag auch vor diesem Punkt
            }
            Sichern();
        }
    }

    /// <summary>Merkt sich, wo das Handy gerade ist. Nur im Speicher; nach einem Neustart kommt gleich der nächste.</summary>
    public void OrtSetzen(SpurPunkt ort) { lock (_sperre) _ort = ort; }

    /// <summary>Was zu senden ist.</summary>
    public (SpurPunkt[] Punkte, SpurPunkt? Ort) Stand() { lock (_sperre) return (_punkte.ToArray(), _ort); }

    /// <summary>Nimmt gesendete Punkte heraus. Was inzwischen dazukam oder zu einer anderen Gruppe gehört, bleibt.</summary>
    public void Bestaetigt(string code, SpurPunkt[] gesendet)
    {
        if (gesendet.Length == 0) return;
        lock (_sperre)
        {
            if (_code != code) return;
            long bis = gesendet[^1].Zeit;
            _punkte.RemoveAll(p => p.Zeit <= bis);
            Sichern();
        }
    }

    public void Leeren()
    {
        lock (_sperre) { _punkte.Clear(); _ort = null; Sichern(); }
    }

    // Erst unter anderem Namen schreiben, dann umbenennen: Es gibt nie eine halbe Datei.
    private void Sichern()
    {
        try
        {
            var punkte = _punkte.Select(p => p.NachFahrt ? new[] { p.Zeit, p.Lat, p.Lon, 1 } : new[] { p.Zeit, p.Lat, p.Lon }).ToList();
            File.WriteAllText(_pfad + ".teil", JsonSerializer.Serialize(new Inhalt(_code, punkte)));
            File.Move(_pfad + ".teil", _pfad, true);
        }
        catch (Exception e) { Debug.WriteLine(e); }
    }
}
