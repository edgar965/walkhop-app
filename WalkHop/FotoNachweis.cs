namespace WalkHop;

/// <summary>Bildunterschrift im Foto-Betrachter mit Urheber und Lizenz. Bei Fotos unter CC-Lizenz ist die Nennung
/// Pflicht; Tippen öffnet die Seite, von der das Foto stammt.</summary>
internal static class FotoNachweis
{
    public static View Unterschrift(Label titel, string nachweis, string quelle)
    {
        if (string.IsNullOrWhiteSpace(nachweis)) return titel;
        bool link = quelle.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        var zeile = new Label
        {
            Text = nachweis, FontSize = 12, TextColor = Color.FromArgb("#cbd5e1"),
            Padding = new Thickness(14, 0, 14, 10), LineBreakMode = LineBreakMode.WordWrap, AutomationId = "foto_nachweis",
            TextDecorations = link ? TextDecorations.Underline : TextDecorations.None,
        };
        if (link)
        {
            var tippen = new TapGestureRecognizer();
            tippen.Tapped += async (_, _) => await Launcher.OpenAsync(quelle);
            zeile.GestureRecognizers.Add(tippen);
        }
        return new VerticalStackLayout { BackgroundColor = titel.BackgroundColor, Children = { titel, zeile } };
    }
}
