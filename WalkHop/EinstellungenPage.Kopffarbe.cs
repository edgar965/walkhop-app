using Microsoft.Maui.Controls.Shapes;

namespace WalkHop;

// Einstellungen → Benutzeroberfläche: Hintergrund der Kopfleiste wählen. Je Farbe eine Zeile, Tippen wirkt sofort.
public partial class EinstellungenPage
{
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
