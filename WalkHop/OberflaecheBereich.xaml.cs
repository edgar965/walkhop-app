using Microsoft.Maui.Controls.Shapes;

namespace WalkHop;

/// <summary>Einstellungen → Benutzeroberfläche: Hintergrund der Kopfleiste und die Farben auf der Karte.</summary>
public partial class OberflaecheBereich : VerticalStackLayout
{
    private readonly FarbWahl[] _farben;

    public OberflaecheBereich()
    {
        InitializeComponent();
        var position = new FarbWahl(Kartenfarbe.Position);
        var gewandert = new FarbWahl(Kartenfarbe.Gewandert);
        var route = new FarbWahl(Kartenfarbe.Route);
        var alternative = new FarbWahl(Kartenfarbe.Alternative);
        route.Gewaehlt += alternative.Zeigen;   // „etwas heller als die Route“ ändert sich mit
        _farben = [position, gewandert, route, alternative];
        StandortBox.Add(position);
        foreach (var wahl in new[] { gewandert, route, alternative })
        {
            if (RoutenBox.Count > 0) RoutenBox.Add(new BoxView { HeightRequest = 1, Color = Color.FromArgb("#eef2f6") });
            RoutenBox.Add(wahl);
        }
        KopffarbenZeigen();
        ReiterZeigen("kopf");
    }

    /// <summary>Setzt die im Code gebauten Texte neu (nach einem Sprachwechsel).</summary>
    public void Anzeigen()
    {
        KopffarbenZeigen();
        foreach (var wahl in _farben) wahl.Zeigen();
    }

    private void OnReiter(object? sender, TappedEventArgs e) => ReiterZeigen(e.Parameter as string ?? "kopf");

    private void ReiterZeigen(string name)
    {
        KopfKarte.IsVisible = name == "kopf";
        StandortKarte.IsVisible = name == "standort";
        RoutenKarte.IsVisible = name == "routen";
        EinstellungenPage.SegSet(SegKopf, LblKopf, name == "kopf");
        EinstellungenPage.SegSet(SegStandort, LblStandort, name == "standort");
        EinstellungenPage.SegSet(SegRouten, LblRouten, name == "routen");
    }

    // Hintergrund der Kopfleiste: je Farbe eine Zeile, Tippen wirkt sofort.
    private void KopffarbenZeigen()
    {
        KopffarbenBox.Clear();
        foreach (var name in Kopffarbe.Namen)
        {
            bool aktiv = name == Kopffarbe.Gewaehlt;
            var feld = new Border
            {
                WidthRequest = 44, HeightRequest = 28, BackgroundColor = Kopffarbe.Farbe(name),
                Stroke = Color.FromArgb("#94a3b8"), StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 6 },
            };
            var text = new Label
            {
                Text = L.T("kopffarbe_" + name), FontSize = 15, TextColor = Color.FromArgb("#0f172a"),
                FontAttributes = aktiv ? FontAttributes.Bold : FontAttributes.None, VerticalOptions = LayoutOptions.Center,
            };
            var haken = new Label
            {
                Text = aktiv ? "✓" : "", FontSize = 18, FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#15803d"), VerticalOptions = LayoutOptions.Center,
            };
            var zeile = new Grid
            {
                AutomationId = "kopffarbe_" + name, Padding = new Thickness(0, 8), ColumnSpacing = 14,
                BackgroundColor = Colors.Transparent,   // damit die ganze Zeile auf Tippen reagiert
                ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            };
            zeile.Add(feld, 0);
            zeile.Add(text, 1);
            zeile.Add(haken, 2);
            var tippen = new TapGestureRecognizer();
            tippen.Tapped += (_, _) => { Kopffarbe.Gewaehlt = name; KopffarbenZeigen(); };
            zeile.GestureRecognizers.Add(tippen);
            KopffarbenBox.Add(zeile);
        }
    }
}
