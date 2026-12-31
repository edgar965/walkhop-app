using System.Globalization;

namespace WalkHop;

/// <summary>Baut die Zeilen der Liste „Meine Routen", nach Monaten gruppiert. Offen ist zuerst nur der neueste Monat: Nach
/// einem Jahr wären es sonst Hunderte Zeilen auf einmal.</summary>
internal sealed class RoutenListe(VerticalStackLayout box)
{
    private static readonly Color Dunkel = Color.FromArgb("#0f172a"), Grau = Color.FromArgb("#475569"), Strich = Color.FromArgb("#eef2f6");

    private List<RoutenZeile> _zeilen = [];
    private HashSet<string>? _offen;   // null, bis es zum ersten Mal etwas zu zeigen gibt

    /// <summary>Zeile angetippt.</summary>
    internal event Action<RoutenZeile>? Getippt;

    /// <summary>„⋯" angetippt.</summary>
    internal event Action<RoutenZeile>? Menue;

    internal void Zeigen(List<RoutenZeile> zeilen)
    {
        _zeilen = zeilen;
        if (zeilen.Count > 0) _offen ??= [Monat(zeilen[0])];
        Zeichnen();
    }

    internal void Zeichnen()
    {
        box.Clear();
        foreach (var monat in _zeilen.GroupBy(Monat))
        {
            bool offen = _offen?.Contains(monat.Key) == true;
            if (box.Count > 0) box.Add(Trenner());
            box.Add(Kopf(monat.Key, monat.First().Tag, monat.Count(), offen));
            if (!offen) continue;
            foreach (var z in monat)
            {
                box.Add(Trenner());
                box.Add(Zeile(z));
            }
        }
    }

    private static string Monat(RoutenZeile z) => z.Tag.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private static BoxView Trenner() => new() { HeightRequest = 1, Color = Strich };

    private Grid Kopf(string monat, DateOnly tag, int anzahl, bool offen)
    {
        var kopf = Reihe("routen_monat_" + monat, new Thickness(0, 12));
        kopf.Add(new Label
        {
            Text = tag.ToString("MMMM yyyy", CultureInfo.CurrentCulture) + $" ({anzahl})", FontSize = 15,
            FontAttributes = FontAttributes.Bold, TextColor = Dunkel, VerticalOptions = LayoutOptions.Center,
        }, 0);
        kopf.Add(new Label { Text = offen ? "▾" : "▸", FontSize = 18, TextColor = Grau, VerticalOptions = LayoutOptions.Center }, 1);
        BeiTipp(kopf, () => { if (!_offen!.Remove(monat)) _offen.Add(monat); Zeichnen(); });
        return kopf;
    }

    private Grid Zeile(RoutenZeile z)
    {
        var zeile = Reihe("route_" + z.Schluessel, new Thickness(0, 8, 0, 8));
        zeile.Add(new VerticalStackLayout
        {
            Spacing = 2, VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = RoutenAktionen.Titel(z), FontSize = 15, TextColor = Dunkel, LineBreakMode = LineBreakMode.TailTruncation },
                new Label { Text = Werte(z), FontSize = 12, TextColor = Grau },
            },
        }, 0);
        var menue = new Button
        {
            Text = "⋯", FontSize = 20, TextColor = Dunkel, BackgroundColor = Colors.Transparent, WidthRequest = 48, HeightRequest = 44,
            Padding = 0, AutomationId = "route_menue_" + z.Schluessel,
        };
        SemanticProperties.SetDescription(menue, L.T("routen_menue"));
        menue.Clicked += (_, _) => Menue?.Invoke(z);
        zeile.Add(menue, 1);
        BeiTipp(zeile, () => Getippt?.Invoke(z));
        return zeile;
    }

    // „14,2 km · 4:10 h"; ohne Zeit bei alten Aufnahmen, die keine haben.
    private static string Werte(RoutenZeile z)
    {
        string text = Format.Strecke(z.Meter, Einst.Einheiten == "imperial");
        if (z.GehzeitS > 0) text += " · " + Format.Zeit(z.GehzeitS / 60.0);
        return z.NurImKonto ? text + " · " + L.T("routen_nur_konto") : text;
    }

    private static Grid Reihe(string id, Thickness rand) => new()
    {
        AutomationId = id, Padding = rand, ColumnSpacing = 8,
        BackgroundColor = Colors.Transparent,   // damit die ganze Zeile auf Tippen reagiert
        ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
    };

    private static void BeiTipp(View ziel, Action tun)
    {
        var tippen = new TapGestureRecognizer();
        tippen.Tapped += (_, _) => tun();
        ziel.GestureRecognizers.Add(tippen);
    }
}
