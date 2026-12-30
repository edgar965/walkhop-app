using System.Diagnostics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;

namespace WalkHop;

// Reiter „Karte“, Abschnitt „Ganze Region herunterladen“: Der Knopf „Region laden“ klappt darunter alle
// Regionen des Servers auf, die Region am eigenen Standort zuerst (Edgars Wunsch, 27.12.2026).
public partial class EinstellungenPage
{
    private List<KartenRegion> _regionen = new();
    private bool _regionenLaden;

    private async void OnRegionLaden(object? sender, TappedEventArgs e)
    {
        if (_laedtOffline || _regionenLaden) return;
        RegionenBox.IsVisible = !RegionenBox.IsVisible;
        if (RegionenBox.IsVisible) await RegionenAnzeigenAsync();
    }

    private async Task RegionenAnzeigenAsync(string? meldung = null)
    {
        if (_regionenLaden || _laedtOffline) return;   // laufenden Fortschritt nicht überschreiben
        _regionenLaden = true;
        try
        {
            if (_regionen.Count == 0)
            {
                RegionStatusLabel.Text = L.T("region_liste_laedt");
                _regionen = await RegionenService.LadeAsync();
            }
            if (_regionen.Count == 0)
            {
                RegionStatusLabel.Text = L.T(RegionenService.Erreicht ? "region_keine" : "region_kein_netz");
                RegionenBox.Children.Clear();
                RegionenBox.Children.Add(Kartenzeile(L.T("region_nochmal"), "", KartenStand.NichtGeladen,
                    () => _ = RegionenAnzeigenAsync(), null));
                return;
            }
            RegionStatusLabel.Text = meldung ?? L.T("region_info");
            var (lat, lon) = await BezugspunktAsync();
            var quelle = MapQuellen.Quelle(Einst.Karte);
            var regionen = _regionen;
            // Nur eingetragene Regionen haben etwas geladen; einzelne Kacheln stammen sonst vom Ansehen der Karte.
            var staende = await Task.Run(() => regionen.Where(r => GeladeneStufe(r) != null)
                .ToDictionary(r => r.Id, r => RegionStand.Pruefen(r, GeladeneStufe(r)!.Value, quelle)));
            var zeilen = new List<IView>();
            foreach (var r in _regionen.OrderBy(r => Enthaelt(r, lat, lon) ? 0 : 1).ThenBy(r => Abstand(r, lat, lon)))
            {
                bool etwasDa = staende.TryGetValue(r.Id, out var stand);
                int stufe = GeladeneStufe(r) ?? 0;
                var (zustand, zeichen, unter) = StandText(r, stand, stufe);
                bool feiner = zustand == KartenStand.Geladen && r.Stufen.Max() > stufe;
                if (feiner) unter += "\n" + L.T("region_feiner", r.Stufen.Max());
                if (Enthaelt(r, lat, lon)) unter = L.T("region_hier") + " · " + unter;
                // Auch in einer anderen Kartenart Geladenes lässt sich hier löschen.
                if (etwasDa && zustand == KartenStand.NichtGeladen)
                    unter += "\n" + L.T("region_andere_art", L.T("km_" + Einst.Karte.ToString().ToLowerInvariant()));
                zeilen.Add(Kartenzeile(zeichen + " " + r.Name, unter, zustand,
                    zustand == KartenStand.Geladen && !feiner ? null : () => _ = RegionLadenAsync(r),
                    etwasDa ? () => _ = KarteLoeschenAsync(OfflinePaket.RegionPraefix + r.Id, r.Name, r) : null));
            }
            // Erst jetzt und in einem Zug tauschen: Eine zwischendurch leere Liste macht die Seite kürzer, und
            // sie springt von „Meine Offline-Karten“ nach oben weg (im Emulator gesehen, 30.12.2026).
            RegionenBox.Children.Clear();
            foreach (var z in zeilen) RegionenBox.Children.Add(z);
        }
        catch (Exception ex) { Debug.WriteLine(ex); RegionStatusLabel.Text = L.T("region_keine"); }
        finally { _regionenLaden = false; }
    }

    // Gewählte Stufe eines (auch angefangenen) Downloads; null = nie heruntergeladen. Pakete älterer
    // App-Versionen kennen sie nicht, die luden immer die Stufe des Servers.
    private static int? GeladeneStufe(KartenRegion r) =>
        OfflinePakete.Laden().FirstOrDefault(p => p.Id == OfflinePaket.RegionPraefix + r.Id) is { } p
            ? p.Gebiet?.MaxZoom ?? r.MaxZoom : null;

    // Zeichen und Unterzeile einer Region: geladen, angefangen oder noch nicht geladen.
    private static (KartenStand zustand, string zeichen, string unter) StandText(
        KartenRegion r, RegionStand? stand, int stufe)
    {
        if (stand is { Vollstaendig: true })
            return (KartenStand.Geladen, "✅", L.T(OfflineManager.Netz(r) != null ? "region_geladen_navi" : "region_geladen", stand.Geladen, stufe));
        if (stand is { KarteVollstaendig: true }) return (KartenStand.Unvollstaendig, "⏸", L.T("region_netz_fehlt"));
        // Eingetragen, aber kaum Kacheln: für eine andere Kartenart geladen.
        if (stand != null && stand.Geladen >= stand.Gesamt * 0.1)
            return (KartenStand.Unvollstaendig, "⏸", L.T("region_angefangen", stand.Geladen, stand.Gesamt, stufe));
        var stufen = string.Join(" · ", r.Stufen.Select(s => L.T("region_stufe_mb", s, Megabyte(r, s))));
        return (KartenStand.NichtGeladen, "📥", L.T(OfflineManager.Netz(r) != null ? "region_zeile_navi" : "region_zeile",
            r.Gruppe, stufen));
    }

    private static string Megabyte(KartenRegion r, int stufe) =>
        (OfflineManager.SchaetzeRegion(r, stufe, new List<FotoPunkt>()).Bytes / 1024.0 / 1024.0).ToString("0");

    // Zoomstufe wählen (Edgars Wunsch, 28.12.2026); 0 = abgebrochen. Zeigt nur, was über das Geladene hinausgeht.
    private async Task<int> StufeWaehlenAsync(KartenRegion r, int mindestens)
    {
        var wahl = r.Stufen.Where(s => s >= mindestens).ToDictionary(
            s => L.T(s >= KartenRegion.FeineStufe ? "region_wahl_fein" : "region_wahl_normal", s, Megabyte(r, s)));
        var antwort = await DisplayActionSheetAsync(L.T("region_wahl_titel", r.Name), L.T("abbrechen"), null, wahl.Keys.ToArray());
        return antwort != null && wahl.TryGetValue(antwort, out int stufe) ? stufe : 0;
    }

    // Letzter bekannter Standort, sonst der Standard-Punkt. Dient nur der Reihenfolge, darum kein Warten auf GPS.
    private static async Task<(double lat, double lon)> BezugspunktAsync()
    {
        try
        {
            var loc = await Ortung.LetzterAsync();
            if (loc != null) return (loc.Latitude, loc.Longitude);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        return (Einst.StandardLat, Einst.StandardLng);
    }

    private static bool Enthaelt(KartenRegion r, double lat, double lon) =>
        lat >= r.MinLat && lat <= r.MaxLat && lon >= r.MinLon && lon <= r.MaxLon;

    private static double Abstand(KartenRegion r, double lat, double lon)
    {
        double dx = (r.MitteLon - lon) * Math.Cos(lat * Math.PI / 180), dy = r.MitteLat - lat;
        return dx * dx + dy * dy;
    }

    // Region speichern: Kacheln (z10 bis zur gewählten Stufe) und verkleinerte Fotos, nach Bestätigung.
    private async Task RegionLadenAsync(KartenRegion region)
    {
        if (_laedtOffline) return;
        int budget = Auth.AlleFunktionen ? int.MaxValue : (Auth.Premium ? 3 : 0) + Auth.OfflineGekauft;
        if (Einst.OfflineAnzahl >= budget)
        {
            bool hin = await DisplayAlertAsync(L.T("offline_titel"), L.T("offline_premium_text"),
                L.T("offline_zum_konto"), L.T("abbrechen"));
            if (hin) await Shell.Current.GoToAsync("//konto");
            return;
        }
        _laedtOffline = true;   // schon vor der Rückfrage: Doppeltippen startet keinen zweiten Lauf
        string? meldung = null;
        try
        {
            var quelle = MapQuellen.Quelle(Einst.Karte);
            int? da = GeladeneStufe(region);
            var vorher = await Task.Run(() => RegionStand.Pruefen(region, da ?? region.Stufen[0], quelle));
            Meldung.Notiz("REGION", $"{region.Id} angetippt, {Einst.Karte}: {vorher.Geladen}/{vorher.Gesamt} Kacheln, Netz fehlt={vorher.NetzFehlt}");
            bool geladen = da != null && vorher.Vollstaendig;
            if (geladen && da >= region.Stufen.Max())
            {
                meldung = L.T("region_schon_da", region.Name);
                await DisplayAlertAsync(region.Name, meldung, L.T("ok"));
                return;
            }
            // Fehlt nur das Straßennetz, bleibt es bei der geladenen Stufe oder einer feineren.
            int stufe = await StufeWaehlenAsync(region, geladen ? da!.Value + 1 : vorher.KarteVollstaendig && da != null ? da.Value : 0);
            if (stufe == 0) return;
            List<FotoPunkt> fotos;
            try { fotos = await FotoService.LadeAsync(); }
            catch (Exception ex) { Debug.WriteLine(ex); fotos = new(); }

            var schaetz = OfflineManager.SchaetzeRegion(region, stufe, fotos);
            Meldung.Notiz("REGION", $"{region.Id} Download gestartet, Stufe {stufe}");
            var prog = new Progress<(int done, int total, string phase)>(p =>
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_laedtOffline)   // verspätete Meldungen nach dem Ende nicht mehr anzeigen
                        RegionStatusLabel.Text = p.phase == "netz" ? L.T("region_fortschritt_netz")
                            : L.T(p.phase == "fotos" ? "region_fortschritt_fotos" : "region_fortschritt_kacheln", p.done, p.total);
                }));
            // Sperrt sich das iPhone, hält iOS die App an und der Download bricht ab.
            BildschirmHalten(true);
            var erg = await Task.Run(() => OfflineManager.LadeRegionAsync(region, stufe, quelle, fotos, prog));
            Meldung.Notiz("REGION", $"{region.Id} Download beendet: ok={erg.Ok}, {erg.Kacheln}/{schaetz.Kacheln} Kacheln, Netzfehler={erg.RoutingFehler} {erg.Fehler}");
            if (!erg.Ok || erg.Kacheln == 0)
            {
                await DisplayAlertAsync(L.T("offline_laden_titel"), L.T("offline_fehler"), L.T("ok"));
                return;
            }
            if (erg.RoutingFehler)
            {
                await DisplayAlertAsync(region.Name, L.T("region_ohne_netz"), L.T("ok"));
                return;
            }
            if (erg.Kacheln < schaetz.Kacheln * RegionStand.VollstaendigAb)
            {
                await DisplayAlertAsync(region.Name, L.T("region_unvollstaendig", erg.Kacheln, schaetz.Kacheln), L.T("ok"));
                return;
            }
            Einst.OfflineAnzahl++;
            var fertig = L.T("region_fertig", region.Name, erg.Kacheln, erg.Fotos, (erg.Bytes / 1024.0 / 1024.0).ToString("0"));
            if (OfflineManager.Netz(region) != null) fertig += "\n\n" + L.T("region_fertig_navi");
            meldung = "✅ " + fertig;
            await DisplayAlertAsync(L.T("offline_titel"), fertig, L.T("ok"));
        }
        catch (Exception ex)
        {
            Meldung.Notiz("REGION", $"{region.Id} Fehler: {ex.Message}");
            await DisplayAlertAsync(L.T("offline_laden_titel"), L.T("offline_fehler"), L.T("ok"));
        }
        finally
        {
            BildschirmHalten(false);
            _laedtOffline = false;
            CacheGroesseAnzeigen();   // aktualisiert Größe + Pakete-Liste
            await RegionenAnzeigenAsync(meldung);
        }
    }

    private static void BildschirmHalten(bool an)
    {
        try { DeviceDisplay.Current.KeepScreenOn = an; } catch (Exception ex) { Debug.WriteLine(ex); }
    }
}
