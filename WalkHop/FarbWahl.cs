using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;

namespace WalkHop;

/// <summary>Auswahl einer <see cref="Kartenfarbe"/>: Überschrift, Name der gewählten Farbe und Kreise zum Antippen.</summary>
public sealed class FarbWahl : VerticalStackLayout
{
    private readonly Kartenfarbe _farbe;

    /// <summary>Eine andere Farbe wurde gewählt.</summary>
    public event Action? Gewaehlt;

    public FarbWahl(Kartenfarbe farbe)
    {
        _farbe = farbe;
        Spacing = 10;
        Padding = new Thickness(0, 12);
        Zeigen();
    }

    /// <summary>Baut die Auswahl neu auf (nach einer Wahl oder einem Sprachwechsel).</summary>
    public void Zeigen()
    {
        Clear();
        Add(new Label { Text = L.T(_farbe.Titel), FontSize = 16, TextColor = Color.FromArgb("#0f172a") });
        Add(new Label { Text = L.T("farbe_" + _farbe.Name), FontSize = 13, TextColor = Color.FromArgb("#475569") });
        // Umbrechen statt einer festen Zeile: Sieben Kreise sind breiter als die Karte eines schmalen Handys.
        // Rand auf allen Seiten gleich: Ohne Rand links schnitt die Reihe den ersten Kreis an (31.12.2026).
        // Der Rand ist das Padding einer Hülle, nicht der Margin des Kreises: FlexLayout rechnet Margin nicht in seine
        // Höhe ein, die Kreise waren unten abgeschnitten (gesehen in der Windows-Fassung, 31.12.2026).
        var reihe = new FlexLayout { Wrap = FlexWrap.Wrap, Direction = FlexDirection.Row };
        foreach (var (name, hex) in _farbe.Auswahl) reihe.Add(new ContentView { Padding = 3, Content = Kreis(name, hex) });
        Add(reihe);
    }

    private Border Kreis(string name, string hex)
    {
        bool aktiv = name == _farbe.Name;
        var kreis = new Border
        {
            AutomationId = $"{_farbe.Titel}_{name}", WidthRequest = 36, HeightRequest = 36,
            BackgroundColor = Color.FromArgb(hex), StrokeShape = new RoundRectangle { CornerRadius = 18 },
            StrokeThickness = 3, Stroke = Color.FromArgb(aktiv ? "#0f172a" : "#e2e8f0"),
        };
        SemanticProperties.SetDescription(kreis, L.T("farbe_" + name));
        var tippen = new TapGestureRecognizer();
        tippen.Tapped += (_, _) =>
        {
            _farbe.Name = name;
            Zeigen();
            Gewaehlt?.Invoke();
        };
        kreis.GestureRecognizers.Add(tippen);
        return kreis;
    }
}
