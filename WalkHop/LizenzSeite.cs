namespace WalkHop;

/// <summary>Lizenztexte der verwendeten Bibliotheken; MIT, BSD und Apache verlangen, dass sie der App beiliegen.
/// Der Text steht in <c>Resources/Raw/lizenzen.txt</c>. Er ist 150 KB lang, darum eine Liste aus Absätzen, die nur
/// das Sichtbare aufbaut, statt eines einzigen Label.</summary>
public sealed class LizenzSeite : ContentPage
{
    private bool _zu;

    private LizenzSeite(IReadOnlyList<string> absaetze)
    {
        BackgroundColor = Colors.White;
        var liste = new CollectionView
        {
            AutomationId = "lizenz_liste",
            ItemsSource = absaetze,
            ItemTemplate = new DataTemplate(() =>
            {
                var text = new Label { FontSize = 13, TextColor = Color.FromArgb("#0f172a"), Padding = new Thickness(16, 5) };
                text.SetBinding(Label.TextProperty, ".");
                return text;
            }),
        };
        var zu = new Button
        {
            AutomationId = "lizenz_zu", Text = L.T("schliessen"), BackgroundColor = Color.FromArgb("#334155"),
            TextColor = Colors.White, CornerRadius = 10, Margin = new Thickness(12),
        };
        zu.Clicked += async (_, _) => await ZuAsync();
        var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };
        grid.Add(liste);
        grid.Add(zu, 0, 1);
        Content = grid;
    }

    public static async Task OeffnenAsync()
    {
        using var leser = new StreamReader(await FileSystem.OpenAppPackageFileAsync("lizenzen.txt"));
        var text = (await leser.ReadToEndAsync()).ReplaceLineEndings("\n");
        var absaetze = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        await Shell.Current.Navigation.PushModalAsync(new LizenzSeite(absaetze));
    }

    // Ein zweites Tippen auf „Schließen“ träfe einen leeren Stapel und ließe die App abstürzen (wie beim Foto-Betrachter).
    private async Task ZuAsync()
    {
        if (_zu || !Navigation.ModalStack.Contains(this)) return;
        _zu = true;
        await Navigation.PopModalAsync();
    }
}
