namespace WalkHop;

/// <summary>Der heute gewanderte Weg als Folge von Linien (<see cref="Wegteile"/>). Bis 31.12.2026 löschte ein Sprung die
/// ganze Spur.
///
/// Nicht thread-sicher; <see cref="Tagesweg"/> sperrt. MAUI-frei, damit das Test-Projekt sie einbinden kann.</summary>
public sealed class Tagesspur(double abstandM = Tagesspur.NormalAbstandM)
{
    public const double NormalAbstandM = 10;
    public const int MaxPunkte = 5000;   // bei 10 m mindestens 50 km, bei 5 m 25 km; begrenzt Speicher und Zeichenzeit

    private WegSammler _sammler = new(abstandM);
    private readonly List<List<SpurPunkt>> _teile = new();
    private DateOnly _tag;
    private int _punkte;

    /// <summary>Ändert sich mit jedem neuen Punkt.</summary>
    public int Stand { get; private set; }

    /// <summary>Verarbeitet eine Messung. Liefert den neuen Wegpunkt oder null, wenn sie nichts beiträgt.</summary>
    public SpurPunkt? Neu(double lat, double lon, double genauigkeit, DateTimeOffset zeit)
    {
        var tag = DateOnly.FromDateTime(zeit.LocalDateTime);
        if (tag < _tag) return null;   // „letzter bekannter Standort" von gestern
        if (_sammler.Neu(lat, lon, genauigkeit, zeit.ToUnixTimeSeconds()) is not { } punkt) return null;
        if (tag > _tag) Beginnen(tag);
        // Nach einem Neustart meldet das Handy zuerst einen Standort, der schon im gespeicherten Weg steht.
        if (_teile.Count > 0 && punkt.Zeit <= _teile[^1][^1].Zeit) return null;
        Aufnehmen(punkt);
        return punkt;
    }

    /// <summary>Setzt den gespeicherten Weg des Tages ein, bevor neue Messungen kommen.</summary>
    public void Fortsetzen(DateOnly tag, IEnumerable<SpurPunkt> punkte)
    {
        Beginnen(tag);
        foreach (var p in punkte) Aufnehmen(p);
        Stand++;
    }

    /// <summary>Neuer Abstand der Wegpunkte; der bisherige Weg bleibt.</summary>
    public void AbstandSetzen(double meter) => _sammler = new WegSammler(meter);

    /// <summary>Vergisst den Weg des Tages.</summary>
    public void Leeren() { Beginnen(_tag); Stand++; }

    /// <summary>Die Linien des Tages, je mindestens zwei Punkte; leer, wenn heute noch nichts gegangen wurde.</summary>
    public IReadOnlyList<SpurPunkt[]> Linien(DateOnly heute)
        => _tag == heute ? _teile.Where(t => t.Count > 1).Select(t => t.ToArray()).ToList() : [];

    private void Beginnen(DateOnly tag) { _teile.Clear(); _punkte = 0; _tag = tag; }

    private void Aufnehmen(SpurPunkt punkt)
    {
        if (_teile.Count == 0 || Wegteile.NeueLinie(_teile[^1][^1], punkt)) _teile.Add(new List<SpurPunkt>());
        _teile[^1].Add(punkt);
        if (++_punkte > MaxPunkte) Kuerzen();
        Stand++;
    }

    // Ein Zehntel auf einmal, damit nicht jeder weitere Punkt die Liste verschiebt.
    private void Kuerzen()
    {
        int weg = MaxPunkte / 10;
        _punkte -= weg;
        while (weg > 0)
        {
            int n = Math.Min(weg, _teile[0].Count);
            _teile[0].RemoveRange(0, n);
            if (_teile[0].Count == 0) _teile.RemoveAt(0);
            weg -= n;
        }
    }
}
