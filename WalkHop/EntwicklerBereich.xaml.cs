namespace WalkHop;

/// <summary>Einstellungen → Allgemein → „Für Entwickler“: Server, ausgeblendete Fehlermeldungen und das
/// Diagnose-Protokoll.</summary>
public partial class EntwicklerBereich : VerticalStackLayout
{
    public EntwicklerBereich()
    {
        InitializeComponent();
    }

    /// <summary>Setzt die im Code gebauten Texte neu (Größe des Protokolls, Sprachwechsel).</summary>
    public void Anzeigen()
    {
        ServerLabel.Text = L.T("server_label", AppConfig.ApiBase);
        long b = ProtokollVersand.Bytes();
        Groesse.Text = b == 0 ? L.T("protokoll_leer") : L.T("protokoll_groesse", b / 1024.0);
    }

    private void OnAufZu(object? sender, TappedEventArgs e)
    {
        Inhalt.IsVisible = !Inhalt.IsVisible;
        Pfeil.Text = Inhalt.IsVisible ? "▴" : "▾";
        if (Inhalt.IsVisible) Anzeigen();
    }

    // Dauerhaft unterdrückte Fehlerarten wieder freigeben, sodass sie erneut als Dialog erscheinen.
    private async void OnFehlerReset(object? sender, EventArgs e)
    {
        Meldung.IgnorierteZuruecksetzen();
        await Shell.Current.DisplayAlertAsync(L.T("nav_einstellungen"), L.T("einst_fehler_reset_ok"), L.T("ok"));
    }

    // Diagnose-Protokoll an den Server senden; bei Erfolg wird es auf dem Gerät gelöscht.
    private async void OnSenden(object? sender, EventArgs e)
    {
        SendenBtn.IsEnabled = false;
        try
        {
            if (ProtokollVersand.Bytes() == 0)
            { await Shell.Current.DisplayAlertAsync(L.T("einst_sec_protokoll"), L.T("protokoll_leer"), L.T("ok")); return; }
            bool ok = await ProtokollVersand.SendenAsync();
            await Shell.Current.DisplayAlertAsync(L.T("einst_sec_protokoll"),
                L.T(ok ? "protokoll_gesendet" : "protokoll_fehler"), L.T("ok"));
        }
        finally { SendenBtn.IsEnabled = true; Anzeigen(); }
    }

    private async void OnLoeschen(object? sender, EventArgs e)
    {
        bool ja = await Shell.Current.DisplayAlertAsync(L.T("einst_sec_protokoll"), L.T("protokoll_loeschen_frage"),
            L.T("einst_logs_loeschen"), L.T("abbrechen"));
        if (!ja) return;
        ProtokollVersand.AllesLoeschen();
        Anzeigen();
    }
}
