using Mapsui.Layers;
using Microsoft.Maui.Dispatching;

namespace WalkHop;

/// <summary>Zeichnet den heute gewanderten Weg (<see cref="Tagesweg"/>) auf eine Karte; je Seite ein Objekt, denn eine
/// Ebene gehört in Mapsui zu genau einer Karte. Anzeige und Farbe stehen in den Einstellungen.
///
/// Eine Uhr statt eines Aufrufs je Messung: Der Aufbau der Linie kostet mit ihrer Länge, und eine Spur, die 2,5 s
/// hinter dem Wanderer endet, fällt nicht auf. So erscheint auch, was erst nach dem Öffnen der Seite geladen ist.</summary>
internal sealed class TageswegEbene
{
    private readonly IDispatcherTimer _uhr;
    private (int stand, DateOnly tag, bool an, string farbe)? _gezeichnet;

    public MemoryLayer Ebene { get; } = new("Tagesweg") { Style = null };

    public TageswegEbene(IDispatcher dispatcher)
    {
        _uhr = dispatcher.CreateTimer();
        _uhr.Interval = TimeSpan.FromMilliseconds(2500);
        _uhr.Tick += (_, _) => Sicherheitsnetz.Geschuetzt(Zeichnen);
    }

    /// <summary>Seite erscheint.</summary>
    public void Start()
    {
        Tagesweg.Laden();
        Zeichnen();
        _uhr.Start();
    }

    /// <summary>Seite verschwindet.</summary>
    public void Stopp() => _uhr.Stop();

    private void Zeichnen()
    {
        var jetzt = (Tagesweg.Stand, DateOnly.FromDateTime(DateTime.Now), Einst.GewanderteAnzeigen, Kartenfarbe.Gewandert.Hex);
        if (jetzt == _gezeichnet) return;
        _gezeichnet = jetzt;
        var (_, heute, an, farbe) = jetzt;
        Ebene.Features = an ? KartenWeg.Zeichnen(Tagesweg.Linien(heute), farbe) : [];
        Ebene.DataHasChanged();
    }
}
