namespace WalkHop;

/// <summary>Eine wählbare Farbe auf der Karte (Einstellungen → Benutzeroberfläche; Edgar, 31.12.2026). Der erste Eintrag
/// der Auswahl ist die Vorgabe. Die Karten lesen <see cref="Hex"/> bei jedem Zeichnen neu.</summary>
public sealed class Kartenfarbe
{
    /// <summary>Punkt und Blickrichtung des eigenen Standorts, auf beiden Karten.</summary>
    public static readonly Kartenfarbe Position = new("position_farbe", "einst_farbe_position",
        ("gruen", "#166534"), ("blau", "#1d4ed8"), ("rot", "#dc2626"), ("orange", "#ea580c"), ("violett", "#7c3aed"), ("schwarz", "#0f172a"));

    /// <summary>Der heute gegangene Weg. Bis 31.12.2026 war Grau die Vorgabe; wer selbst gewählt hat, behält seine Farbe.</summary>
    public static readonly Kartenfarbe Gewandert = new("gewanderte_farbe", "einst_farbe_gewandert",
        ("gelb", "#facc15"), ("grau", "#6b7280"), ("blau", "#3b82f6"), ("gruen", "#16a34a"), ("orange", "#f59e0b"), ("rot", "#ef4444"),
        ("violett", "#8b5cf6"));

    /// <summary>Die Route, der die Navigation folgt, samt Richtungspfeil und gepunkteten Enden.</summary>
    public static readonly Kartenfarbe Route = new("route_farbe", "einst_farbe_route",
        ("blau", "#1d6fe0"), ("gruen", "#16a34a"), ("rot", "#e2231a"), ("orange", "#ea580c"), ("violett", "#7c3aed"), ("schwarz", "#0f172a"));

    /// <summary>Nicht gewählte Routen. „heller“ folgt der Farbe der Route, auch wenn diese später geändert wird.</summary>
    public static readonly Kartenfarbe Alternative = new("alternative_farbe", "einst_farbe_alternative",
        ("heller", ""), ("grau", "#94a3b8"), ("gruen", "#86efac"), ("rot", "#fca5a5"), ("orange", "#fdba74"), ("violett", "#c4b5fd"));

    private readonly string _speicher;
    private readonly (string Name, string Hex)[] _auswahl;

    private Kartenfarbe(string speicher, string titel, params (string Name, string Hex)[] auswahl)
    {
        _speicher = speicher;
        Titel = titel;
        _auswahl = auswahl;
    }

    /// <summary>Textschlüssel der Überschrift.</summary>
    public string Titel { get; }

    /// <summary>Kennungen der Auswahl (Textschlüssel „farbe_…“) mit der Farbe, die sie gerade ergeben.</summary>
    public IEnumerable<(string Name, string Hex)> Auswahl => _auswahl.Select(e => (e.Name, Aufgeloest(e.Hex)));

    public string Hex => Aufgeloest(Gewaehlt.Hex);

    public string Name
    {
        get => Gewaehlt.Name;
        set => Preferences.Set(_speicher, _auswahl.First(e => e.Name == value).Hex);
    }

    // Gespeichert ist der Farbwert, nicht der Name: So gilt weiter, was für die gewanderte Route schon gewählt war.
    private (string Name, string Hex) Gewaehlt
    {
        get
        {
            var hex = Preferences.Get(_speicher, _auswahl[0].Hex);
            int i = Array.FindIndex(_auswahl, e => e.Hex == hex);
            return _auswahl[Math.Max(i, 0)];
        }
    }

    private static string Aufgeloest(string hex) => hex.Length > 0 ? hex : Farbton.Heller(Route.Hex, 0.45);
}
