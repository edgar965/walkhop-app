using System.Diagnostics;
using Mapsui;
using Mapsui.Projections;

namespace WalkHop;

// Karte rund um den Standort speichern, belegter Speicher, alles löschen.
public partial class EinstellungenPage
{
    private const int UmgebungMinZoom = 13;
    // Notbremse. Gerechnet bis Stufe 16: im Harz höchstens 411 Bilder, auf 70 Grad Nord 1.262 (Kacheln sind dort kleiner).
    private const int UmgebungMaxKacheln = 1500;

    private bool _laedtOffline;
    private int _cacheZaehlung;

    // Gezählt wird im Hintergrund: Die größte Region hat mit Stufe 15 73.289 Kacheln, also ebenso viele Dateien.
    private async void CacheGroesseAnzeigen()
    {
        PaketeAnzeigen();   // gespeicherte Offline-Pakete mit aktualisieren
        int nr = ++_cacheZaehlung;
        string text;
        try
        {
            long bytes = await Task.Run(() => !Directory.Exists(OfflineKarte.CacheDir) ? 0 :
                Directory.EnumerateFiles(OfflineKarte.CacheDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length));
            text = bytes == 0 ? L.T("cache_leer") : L.T("cache_info", bytes / 1024.0 / 1024.0);
        }
        catch (Exception ex) { Debug.WriteLine(ex); text = L.T("cache_strich"); }
        if (nr == _cacheZaehlung && !_laedtOffline) CacheLabel.Text = text;   // überholte Zählung nicht mehr zeigen
    }

    // In den Einstellungen gibt es keinen Kartenausschnitt, darum gilt die Umgebung des Standorts.
    private async void OnOfflineLaden(object? sender, EventArgs e)
    {
        if (_laedtOffline) return;
        Location? loc = null;
        try
        {
            loc = await Ortung.LetzterAsync()
                  ?? await Ortung.HolenAsync(TimeSpan.FromSeconds(8));
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        if (loc == null)
        {
            await DisplayAlertAsync(L.T("offline_laden_titel"), L.T("offline_kein_standort"), L.T("ok"));
            return;
        }

        _laedtOffline = true;   // schon vor der Rückfrage: Doppeltippen startet keinen zweiten Lauf
        OfflineLadenBtn.IsEnabled = false;
        var (x, y) = SphericalMercator.FromLonLat(loc.Longitude, loc.Latitude);
        double r = UmgebungRadiusKm * 1000.0 / Math.Max(0.1, Math.Cos(loc.Latitude * Math.PI / 180));   // Radius (km→m) in Web-Mercator-Einheiten
        OfflineGebiet Bis(int s) => OfflineManager.Ausschnitt(new MRect(x - r, y - r, x + r, y + r), UmgebungMinZoom, s, UmgebungMaxKacheln);
        var prog = new Progress<(int done, int total)>(p =>
            Hauptfaden.Tun(() => { if (_laedtOffline) CacheLabel.Text = L.T("offline_fortschritt", p.done, p.total); }));
        try
        {
            var quelle = MapQuellen.Offline;
            int stufe = await StufenWahl.FragenAsync(this, L.T("einst_offline_laden_btn"), s => Bis(s).Schaetzung(quelle.Schema).Bytes);
            if (stufe == 0) return;
            var gebiet = Bis(stufe);
            var erg = await Task.Run(() => OfflineKarte.DownloadAsync(quelle, gebiet, prog));
            if (erg.Da > 0) OfflineManager.AusschnittEintragen(gebiet, erg.Da, quelle.Schema);
            await DisplayAlertAsync(L.T("offline_titel"),
                erg.Grenze ? L.T("offline_tagesgrenze", Kachelgrenze.JeTag)
                : erg.Da > 0 ? L.T("offline_gespeichert", erg.Da) + OfflineManager.KartenartHinweis
                : L.T("offline_nichts_geladen"), L.T("ok"));
        }
        catch (Exception ex) { Debug.WriteLine(ex); await DisplayAlertAsync(L.T("offline_laden_titel"), L.T("offline_fehler"), L.T("ok")); }
        finally
        {
            _laedtOffline = false;
            OfflineLadenBtn.IsEnabled = true;
            CacheGroesseAnzeigen();
        }
    }

    private async void OnCacheLeeren(object? sender, EventArgs e)
    {
        bool ja = await DisplayAlertAsync(L.T("cache_leeren_titel"), L.T("cache_leeren_frage"), L.T("cache_leeren_btn"), L.T("abbrechen"));
        if (!ja) return;
        try
        {
            if (Directory.Exists(OfflineKarte.CacheDir))
                KartenArchiv.Aendern(() => Directory.Delete(OfflineKarte.CacheDir, true));
        }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Offline-Karten löschen", ex); }
        CacheGroesseAnzeigen();
        if (RegionenBox.IsVisible) await RegionenAnzeigenAsync();   // sonst stünde dort weiter „geladen“
    }
}
