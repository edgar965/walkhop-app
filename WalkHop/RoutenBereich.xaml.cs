namespace WalkHop;

/// <summary>Einstellungen → Routen: Schalter und Liste. Die Zeilen baut <see cref="RoutenListe"/>.</summary>
public partial class RoutenBereich : VerticalStackLayout
{
    private readonly RoutenListe _liste;
    private bool _setzt;   // die Schalter bewegt gerade der Code, nicht der Nutzer
    private int _lauf;     // nur der letzte Aufruf von LadenAsync zeichnet

    public RoutenBereich()
    {
        InitializeComponent();
        _liste = new RoutenListe(ListeBox);
        _liste.Getippt += async z => await TunAsync(async seite => { await RoutenAktionen.ZeigenAsync(seite, z); return false; });
        _liste.Menue += async z => await TunAsync(seite => RoutenAktionen.MenueAsync(seite, z));
        SchalterZeigen();
    }

    /// <summary>Zeichnet nach einem Sprachwechsel neu.</summary>
    public void Anzeigen() => _liste.Zeichnen();

    /// <summary>Liest die Routen neu ein: erst die vom Gerät, dann Orte und das Konto, denn beides kann dauern.</summary>
    public async Task LadenAsync()
    {
        int lauf = ++_lauf;
        SchalterZeigen();
        try
        {
            var lokal = await Task.Run(Tagesweg.Ordner.Liste);
            if (lauf != _lauf) return;
            Zeigen(RoutenZeile.Zusammen(lokal, null));
            if (await Task.Run(() => RoutenOrte.Nachtragen(lokal))) lokal = await Task.Run(Tagesweg.Ordner.Liste);
            var server = RoutenAbgleich.KontoDa ? await RoutenAbgleich.Dienst.ListeAsync() : null;
            if (lauf == _lauf) Zeigen(RoutenZeile.Zusammen(lokal, server));
        }
        catch (Exception ex) { Meldung.Fehler("Routen laden", ex); }
    }

    private void Zeigen(List<RoutenZeile> zeilen)
    {
        LeerText.IsVisible = zeilen.Count == 0;
        _liste.Zeigen(zeilen);
    }

    private void SchalterZeigen()
    {
        _setzt = true;
        SpeichernSchalter.IsToggled = Einst.RoutenSpeichern;
        ServerSchalter.IsToggled = Einst.RoutenAufServer;
        _setzt = false;
        AbstandZeile.IsVisible = Einst.RoutenSpeichern;
        int abstand = Einst.RoutenAbstandM;
        EinstellungenPage.SegSet(Seg5, Lbl5, abstand == 5);
        EinstellungenPage.SegSet(Seg10, Lbl10, abstand == 10);
        EinstellungenPage.SegSet(Seg50, Lbl50, abstand == 50);
    }

    private void OnSpeichern(object? sender, ToggledEventArgs e)
    {
        if (_setzt) return;
        Einst.RoutenSpeichern = e.Value;
        SchalterZeigen();
    }

    private void OnAbstand(object? sender, TappedEventArgs e)
    {
        if (int.TryParse(e.Parameter as string, out int meter)) Einst.RoutenAbstandM = meter;
        SchalterZeigen();
    }

    private async void OnServer(object? sender, ToggledEventArgs e)
    {
        if (_setzt) return;
        await TunAsync(e.Value ? EinschaltenAsync : AusschaltenAsync);
        SchalterZeigen();   // zurück auf aus, wenn das Konto fehlt oder der Nutzer ablehnt
    }

    private static async Task<bool> EinschaltenAsync(Page seite)
    {
        if (!RoutenAbgleich.KontoDa)
        {
            if (await seite.DisplayAlertAsync(L.T("routen_konto_titel"), L.T("routen_konto_text"), L.T("einst_tab_konto"), L.T("abbrechen")))
                await EinstellungenPage.KontoOeffnenAsync();
            return false;
        }
        // Standortverlauf auf dem Server: nur mit ausdrücklichem Ja (Datenschutztext, Abschnitt „Gewanderte Routen").
        if (!await seite.DisplayAlertAsync(L.T("routen_server_titel"), L.T("routen_server_frage"), L.T("routen_server_ja"), L.T("abbrechen")))
            return false;
        Einst.RoutenAufServer = true;
        RoutenAbgleich.Anstossen();
        return false;
    }

    private static async Task<bool> AusschaltenAsync(Page seite)
    {
        Einst.RoutenAufServer = false;
        if (!await seite.DisplayAlertAsync(L.T("routen_server_titel"), L.T("routen_server_aus_frage"),
                L.T("routen_server_aus_loeschen"), L.T("routen_server_aus_lassen"))) return false;
        if (await RoutenAbgleich.ServerLeerenAsync()) return true;
        await seite.DisplayAlertAsync(L.T("fehler_titel"), L.T("routen_server_fehler"), L.T("ok"));
        return false;
    }

    // Führt eine Aktion mit der Seite aus und lädt die Liste neu, wenn sie sich geändert hat.
    private async Task TunAsync(Func<Page, Task<bool>> aktion)
    {
        try
        {
            if (Shell.Current?.CurrentPage is { } seite && await aktion(seite)) await LadenAsync();
        }
        catch (Exception ex) { Meldung.Fehler("Routen", ex); }
    }
}
