using System.Diagnostics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Graphics;

namespace WalkHop;

// Reiter „Karte“, Abschnitt „Ganze Region herunterladen“: Der Knopf „Region laden“ klappt darunter alle
// Regionen des Servers auf, die Region am eigenen Standort zuerst (Edgars Wunsch, 27.12.2026).
public partial class EinstellungenPage
{
    // Ab diesem Anteil geladener Kacheln gilt eine Region als vollständig; am Rand der Region
    // weichen Schätzung und Kachelschema leicht voneinander ab.
    private const double VollstaendigAb = 0.95;

    private List<KartenRegion> _regionen = new();
    private bool _regionenLaden;

    private async void OnRegionLaden(object? sender, TappedEventArgs e)
    {
        if (_laedtOffline || _regionenLaden) return;
        RegionenBox.IsVisible = !RegionenBox.IsVisible;
        if (RegionenBox.IsVisible) await RegionenAnzeigenAsync();
    }

    private async Task RegionenAnzeigenAsync()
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
            RegionenBox.Children.Clear();
            if (_regionen.Count == 0)
            {
                RegionStatusLabel.Text = L.T("region_keine");
                RegionenBox.Children.Add(Zeile(L.T("region_nochmal"), "", false, () => _ = RegionenAnzeigenAsync()));
                return;
            }
            RegionStatusLabel.Text = L.T("region_info");
            var (lat, lon) = await BezugspunktAsync();
            foreach (var r in _regionen.OrderBy(r => Enthaelt(r, lat, lon) ? 0 : 1).ThenBy(r => Abstand(r, lat, lon)))
            {
                var s = OfflineManager.SchaetzeRegion(r, new List<FotoPunkt>());
                RegionenBox.Children.Add(Zeile("📥 " + r.Name,
                    L.T(OfflineManager.Netz(r) != null ? "region_zeile_navi" : "region_zeile",
                        r.Gruppe, (s.Bytes / 1024.0 / 1024.0).ToString("0"), r.MaxZoom),
                    Enthaelt(r, lat, lon), () => _ = RegionLadenAsync(r)));
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); RegionStatusLabel.Text = L.T("region_keine"); }
        finally { _regionenLaden = false; }
    }

    // Letzter bekannter Standort, sonst der Standard-Punkt. Dient nur der Reihenfolge, darum kein Warten auf GPS.
    private static async Task<(double lat, double lon)> BezugspunktAsync()
    {
        try
        {
            var loc = await Geolocation.GetLastKnownLocationAsync();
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

    // Antippbare Zeile aus Border + Label wie die übrigen Schalter dieser Seite.
    private static Border Zeile(string titel, string unter, bool hervor, Action tippen)
    {
        var texte = new VerticalStackLayout { Spacing = 2 };
        texte.Add(new Label
        {
            Text = titel, FontSize = 15, FontAttributes = FontAttributes.Bold,
            TextColor = hervor ? Colors.White : Color.FromArgb("#0f172a"),
        });
        if (unter.Length > 0)
            texte.Add(new Label
            {
                Text = unter, FontSize = 12,
                TextColor = hervor ? Colors.White : Color.FromArgb("#64748b"),
            });
        var zeile = new Border
        {
            BackgroundColor = Color.FromArgb(hervor ? "#0d9488" : "#f1f5f9"),
            StrokeThickness = 0, Padding = new Thickness(14, 12),
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = texte,
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => tippen();
        zeile.GestureRecognizers.Add(tap);
        return zeile;
    }

    // Region speichern: Kacheln (z10 bis region.MaxZoom, gedeckelt) und verkleinerte Fotos, nach Bestätigung.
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
        try
        {
            List<FotoPunkt> fotos;
            try { fotos = await FotoService.LadeAsync(); }
            catch (Exception ex) { Debug.WriteLine(ex); fotos = new(); }

            var schaetz = OfflineManager.SchaetzeRegion(region, fotos);
            bool los = await DisplayAlertAsync(region.Name,
                L.T("region_schaetzung", schaetz.Kacheln, schaetz.Fotos, (schaetz.Bytes / 1024.0 / 1024.0).ToString("0")),
                L.T("region_laden_btn"), L.T("abbrechen"));
            if (!los) return;

            var quelle = MapQuellen.Quelle(Einst.Karte);
            var prog = new Progress<(int done, int total, string phase)>(p =>
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_laedtOffline)   // verspätete Meldungen nach dem Ende nicht mehr anzeigen
                        RegionStatusLabel.Text = p.phase == "netz" ? L.T("region_fortschritt_netz")
                            : L.T(p.phase == "fotos" ? "region_fortschritt_fotos" : "region_fortschritt_kacheln", p.done, p.total);
                }));
            // Sperrt sich das iPhone, hält iOS die App an und der Download bricht ab.
            BildschirmHalten(true);
            var erg = await Task.Run(() => OfflineManager.LadeRegionAsync(region, quelle, fotos, prog));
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
            if (erg.Kacheln < schaetz.Kacheln * VollstaendigAb)
            {
                await DisplayAlertAsync(region.Name, L.T("region_unvollstaendig", erg.Kacheln, schaetz.Kacheln), L.T("ok"));
                return;
            }
            Einst.OfflineAnzahl++;
            var fertig = L.T("region_fertig", region.Name, erg.Kacheln, erg.Fotos, (erg.Bytes / 1024.0 / 1024.0).ToString("0"));
            if (OfflineManager.Netz(region) != null) fertig += "\n\n" + L.T("region_fertig_navi");
            await DisplayAlertAsync(L.T("offline_titel"), fertig, L.T("ok"));
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            await DisplayAlertAsync(L.T("offline_laden_titel"), L.T("offline_fehler"), L.T("ok"));
        }
        finally
        {
            BildschirmHalten(false);
            _laedtOffline = false;
            RegionStatusLabel.Text = L.T("region_info");
            CacheGroesseAnzeigen();   // aktualisiert Größe + Pakete-Liste
        }
    }

    private static void BildschirmHalten(bool an)
    {
        try { DeviceDisplay.Current.KeepScreenOn = an; } catch (Exception ex) { Debug.WriteLine(ex); }
    }
}
