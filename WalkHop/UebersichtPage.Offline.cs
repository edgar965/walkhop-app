using System.Diagnostics;

namespace WalkHop;

// „Tour offline speichern“ im Tour-Fenster: Karte als Streifen entlang des Weges und die Fotos am Weg.
public partial class UebersichtPage
{
    /// <summary>Streifenbreiten je Seite in Kilometern; die erste ist die Vorgabe.</summary>
    private static readonly int[] StreifenKm = { 3, 5, 10 };

    // Selbst errechnete Rundwanderungen haben keine Nummer: feste Id aus dem Startpunkt.
    private static string TourPaketId(TourInfo t) =>
        t.Id > 0 ? t.Id.ToString() : $"gen-{t.Route[0].lat:F4}-{t.Route[0].lon:F4}";

    private void DlgOfflineAnzeigen(TourInfo t)
    {
        if (t.Route.Count < 2) { DlgOfflineBtn.IsVisible = false; return; }
        DlgOfflineBtn.IsVisible = true;
        DlgOfflineBtn.Text = L.T(OfflinePakete.Enthaelt("tour:" + TourPaketId(t)) ? "dlg_offline_da" : "dlg_offline_btn");
    }

    private async void OnDialogOffline(object? sender, EventArgs e)
    {
        var t = _gewaehlt;
        if (t == null || t.Route.Count < 2) return;
        DlgOfflineBtn.IsEnabled = false;
        try
        {
            try { if (_fotos.Count == 0) _fotos = await FotoService.LadeAsync(); }
            catch (Exception ex) { Debug.WriteLine(ex); }
            var fotos = _fotos;
            double km = await StreifenWaehlenAsync(t, fotos);
            if (km <= 0) return;
            int stufe = await StufenWahl.FragenAsync(this, L.T("region_wahl_titel", t.Name),
                s => OfflineManager.SchaetzeTour(t.Route, km, s, fotos).Bytes);
            if (stufe == 0) return;
            var prog = new Progress<(int done, int total, string phase)>(p =>
                Hauptfaden.Tun(() =>
                    Status(L.T(p.phase == "fotos" ? "region_fortschritt_fotos" : "region_fortschritt_kacheln", p.done, p.total))));
            Bildschirm.Wach(true);
            var erg = await Task.Run(() => OfflineManager.LadeTourAsync(TourPaketId(t), t.Name, t.Route, km, stufe, MapQuellen.Offline, fotos, prog));
            Status(null);
            if (_gewaehlt == t) DlgOfflineAnzeigen(t);
            await DisplayAlertAsync(L.T(erg.Ok ? "offline_titel" : "offline_laden_titel"),
                erg.Grenze ? L.T("offline_tagesgrenze", Kachelgrenze.JeTag)
                : !erg.Ok || erg.Kacheln == 0 ? L.T("offline_nichts_geladen")
                : L.T("offline_paket_fertig", t.Name, erg.Kacheln, erg.Fotos, StufenWahl.Megabyte(erg.Bytes))
                  + OfflineManager.KartenartHinweis,
                L.T("ok"));
        }
        catch (Exception ex) { Debug.WriteLine(ex); Status(null); Meldung.Fehler("Tour offline speichern", ex); }
        finally { Bildschirm.Wach(false); DlgOfflineBtn.IsEnabled = true; }
    }

    // Breite wählen, mit Zahl der Bilder und Größe in der feinsten Stufe; 0 = abgebrochen.
    private async Task<double> StreifenWaehlenAsync(TourInfo t, List<FotoPunkt> fotos)
    {
        var wahl = await Task.Run(() => StreifenKm.ToDictionary(km =>
        {
            var s = OfflineManager.SchaetzeTour(t.Route, km, StufenWahl.Fein, fotos);
            return L.T("tour_streifen", Format.Strecke(km * 1000, Einst.Einheiten == "imperial"), s.Kacheln, StufenWahl.Megabyte(s.Bytes));
        }));
        var antwort = await DisplayActionSheetAsync(L.T("tour_streifen_titel"), L.T("abbrechen"), null, wahl.Keys.ToArray());
        return antwort != null && wahl.TryGetValue(antwort, out int breite) ? breite : 0;
    }
}
