namespace WalkHop;

/// <summary>Kleine Zeile unten auf einer Karte: „© OpenStreetMap-Mitwirkende …“. Tippen zeigt die Verweise.
/// Über Satellitenbildern steht das Mapbox-Logo darüber; Mapbox verlangt es, unverändert
/// (docs.mapbox.com/help/dive-deeper/attribution). Beides in einem Stapel, damit es gemeinsam rückt.</summary>
public sealed class QuelleZeile : VerticalStackLayout
{
    private readonly Label _zeile = new()
    {
        AutomationId = "karten_quelle",
        FontSize = 10,
        TextColor = Color.FromArgb("#334155"),
        BackgroundColor = Color.FromArgb("#ccffffff"),
        Padding = new Thickness(5, 2),
        HorizontalOptions = LayoutOptions.Start,
    };

    private readonly Image _logo = new()
    {
        AutomationId = "karten_logo",
        Source = "mapbox_logo.png",
        WidthRequest = 89,
        HeightRequest = 20,
        HorizontalOptions = LayoutOptions.Start,
        InputTransparent = true,
        IsVisible = false,
    };

    private Kartenmodus _modus;
    private bool _wege;

    public QuelleZeile()
    {
        Spacing = 3;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.End;
        // Neben Logo und Text soll die Karte weiter auf Finger reagieren.
        InputTransparent = true;
        CascadeInputTransparent = false;
        Children.Add(_logo);
        Children.Add(_zeile);
        var tippen = new TapGestureRecognizer();
        tippen.Tapped += async (_, _) => await ListeZeigenAsync();
        _zeile.GestureRecognizers.Add(tippen);
        L.Geaendert += () => Zeigen(_modus, _wege);
    }

    public void Zeigen(Kartenmodus modus, bool wege = false)
    {
        (_modus, _wege) = (modus, wege);
        _zeile.Text = Kartenquelle.Kurz(modus, wege);
        _logo.IsVisible = modus == Kartenmodus.Satellit;
    }

    private async Task ListeZeigenAsync()
    {
        var verweise = Kartenquelle.Verweise(_modus, _wege);
        var wahl = await Shell.Current.DisplayActionSheetAsync(L.T("quelle_titel"), L.T("schliessen"), null,
            verweise.Select(v => v.Name).ToArray());
        var url = verweise.FirstOrDefault(v => v.Name == wahl).Url;
        if (url != null) await Launcher.OpenAsync(url);
    }
}
