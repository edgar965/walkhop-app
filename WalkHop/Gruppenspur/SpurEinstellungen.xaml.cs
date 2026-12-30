using Microsoft.Maui.Controls.Shapes;

namespace WalkHop;

/// <summary>Bedienung der Gruppenspur im Tab „Gruppe“: Zustimmung nachholen, Mitglieder sehen (und als Ersteller entfernen),
/// Teilen anhalten, eigenen Weg löschen.</summary>
public partial class SpurEinstellungen : VerticalStackLayout
{
    private bool _laedt;

    public SpurEinstellungen()
    {
        InitializeComponent();
        Loaded += (_, _) => { GruppenSpur.Geaendert -= Anzeigen; GruppenSpur.Geaendert += Anzeigen; Anzeigen(); };
        Unloaded += (_, _) => GruppenSpur.Geaendert -= Anzeigen;
    }

    public void Anzeigen()
    {
        bool dabei = GruppenSpur.Zugestimmt, pause = GruppenSpur.Pausiert;
        ZustimmenBtn.IsVisible = GruppeLive.Aktiv && !dabei;
        LoeschenBtn.IsVisible = MitgliederTitel.IsVisible = MitgliederBox.IsVisible = dabei;
        PauseBtn.Text = L.T(pause ? "spur_weiter" : "spur_pause");
        StandLabel.Text = L.T(pause ? "spur_stand_pause" : !dabei ? "spur_stand_nur_live"
            : Einst.GruppenSchluessel.Length == 0 ? "spur_stand_kein_netz" : "spur_stand_an");
        MitgliederZeigen();
    }

    /// <summary>Lädt die Mitglieder neu, wenn der Tab aufgeht.</summary>
    public async Task LadenAsync()
    {
        if (_laedt || !GruppenSpur.Zugestimmt) return;
        _laedt = true;
        try { await GruppenSpur.LesenAsync(sofort: true); }
        finally { _laedt = false; }
        Anzeigen();
    }

    private void MitgliederZeigen()
    {
        MitgliederBox.Children.Clear();
        var stand = GruppenSpur.Stand;
        if (stand == null)
        {
            MitgliederBox.Children.Add(new Label { Text = L.T("spur_mitglieder_offen"), FontSize = 13, TextColor = Color.FromArgb("#64748b") });
            return;
        }
        long jetzt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        for (int i = 0; i < stand.Personen.Count; i++) MitgliederBox.Children.Add(Zeile(stand.Personen[i], i, stand.Ersteller, jetzt));
    }

    private Grid Zeile(SpurPerson person, int platz, bool darfEntfernen, long jetzt)
    {
        var zeile = new Grid
        {
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 10, MinimumHeightRequest = 40,
        };
        zeile.Add(new Ellipse
        {
            Fill = new SolidColorBrush(Color.FromArgb(SpurZeichner.Farbe(platz))), WidthRequest = 14, HeightRequest = 14, VerticalOptions = LayoutOptions.Center,
        });
        string alter = person.Ort is { } ort ? SpurZeichner.AlterText(ort.Zeit, jetzt) : L.T("spur_kein_ort");
        zeile.Add(new Label
        {
            Text = $"{(person.Ich ? L.T("spur_ich", person.Name) : person.Name)} · {alter}",
            FontSize = 14, TextColor = Color.FromArgb("#0f172a"), VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation,
        }, 1);
        if (!darfEntfernen || person.Ich) return zeile;
        var weg = new Button
        {
            Text = L.T("spur_entfernen"), AutomationId = "spur_entfernen", FontSize = 13, Padding = new Thickness(10, 0), HeightRequest = 40,
            BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#e2231a"),
        };
        weg.Clicked += async (_, _) => await EntfernenAsync(person);
        zeile.Add(weg, 2);
        return zeile;
    }

    private async Task EntfernenAsync(SpurPerson person)
    {
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        if (!await seite.DisplayAlertAsync(L.T("gruppe_titel"), L.T("spur_entfernen_frage", person.Name), L.T("spur_entfernen"), L.T("abbrechen"))) return;
        if (!await GruppenSpur.EntfernenAsync(person.Id)) await KeinNetzAsync(seite);
    }

    private async void OnZustimmen(object? sender, EventArgs e)
    {
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        if (await GruppenZustimmung.FragenAsync(seite, GruppeLive.Name.Length > 0 ? GruppeLive.Name : GruppeLive.Titel)) GruppenSpur.Zustimmen();
    }

    private void OnPause(object? sender, EventArgs e) => GruppenSpur.Pausiert = !GruppenSpur.Pausiert;

    private async void OnLoeschen(object? sender, EventArgs e)
    {
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        if (!await seite.DisplayAlertAsync(L.T("spur_loeschen"), L.T("spur_loeschen_frage"), L.T("spur_loeschen_ja"), L.T("abbrechen"))) return;
        if (!await GruppenSpur.WegLoeschenAsync()) await KeinNetzAsync(seite);
    }

    private static Task KeinNetzAsync(Page seite) => seite.DisplayAlertAsync(L.T("fehler_titel"), L.T("spur_kein_netz"), L.T("ok"));
}
