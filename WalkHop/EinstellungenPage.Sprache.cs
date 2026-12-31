namespace WalkHop;

/// <summary>Einstellungen: App-Sprache und Navigationssprache wählen.</summary>
public partial class EinstellungenPage
{
    private async void OnSpracheWechseln(object? sender, TappedEventArgs e)
    {
        if (await SpracheWaehlenAsync("einst_app_sprache") is not { } wahl) return;
        // Lokalisierung wechselt + persistiert + steuert NUR die Oberfläche.
        Lokalisierung.Instanz.Wechsle(wahl.Kuerzel);
        SpracheLabelSetzen();
        // Solange der Nutzer die Navi-Sprache nicht explizit gewählt hat, folgt sie der App-Sprache
        // (Einst.NaviSprache liefert dann den App-Sprachwert) → Anzeige mitziehen.
        NaviSpracheLabelSetzen();
    }

    // NUR die Navigationssprache (Sprachansagen + Routing-Anweisungen). Bewusst KEIN Lokalisierung.Wechsle und
    // KEIN Einst.Sprache: die App-Oberfläche bleibt unverändert.
    private async void OnNaviSpracheWechseln(object? sender, TappedEventArgs e)
    {
        if (await SpracheWaehlenAsync("einst_navisprache") is not { } wahl) return;
        Einst.NaviSprache = wahl.Kuerzel;
        NaviSpracheLabelSetzen();
    }

    // Null = abgebrochen.
    private async Task<AppSprache?> SpracheWaehlenAsync(string titel)
    {
        var antwort = await DisplayActionSheetAsync(L.T(titel), L.T("abbrechen"), null, Sprachen.Alle.Select(s => s.Name).ToArray());
        return Sprachen.Alle.FirstOrDefault(s => s.Name == antwort);
    }

    private void SpracheLabelSetzen() => SpracheWert.Text = Sprachen.Finde(Einst.Sprache).Name;

    private void NaviSpracheLabelSetzen() => NaviSpracheWert.Text = Sprachen.Finde(Einst.NaviSprache).Name;
}
