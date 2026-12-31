using System.Diagnostics;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Projections;

namespace WalkHop;

/// <summary>Suche auf der Karte: Tour-Namen, Orte und die kompakte Suchzeile.</summary>
public partial class UebersichtPage
{
    // Dediziertes Orts-Eingabefeld (im aufgeklappten Fenster).
    private void OnOrtSuche(object? sender, EventArgs e) => _ = OrtSuchen((OrtEntry.Text ?? "").Trim());

    // Enter/Such-Knopf im HAUPT-Suchfeld: findet jetzt auch ORTE, nicht nur Tour-Namen. Gibt es
    // Touren mit diesem Namen, bleibt es eine Namenssuche (der Live-Filter über OnSuche greift bereits).
    // Sonst wird der Text als Ort/Adresse interpretiert (Geocoding) und die Karte springt dorthin –
    // der Namensfilter wird gelöst, damit die Touren im Umkreis des Orts sichtbar werden.
    private async void OnSuchfeldOrt(object? sender, EventArgs e)
    {
        Suchfeld.Unfocus();   // Tastatur einklappen, damit Karte und Treffer zu sehen sind
        string q = (Suchfeld.Text ?? "").Trim();
        if (q.Length < 2) return;
        var treffer = _alle.Where(t => t.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        if (treffer.Count > 0) { TrefferZeigen(treffer); return; }   // Namenstreffer → Filter behalten
        // Namensfilter lösen (Umkreis-Touren nach dem Sprung zeigen). Schlägt die Ortssuche fehl,
        // den vorherigen Filter zurücksetzen – so passen Suchfeld-Text und angezeigte Liste weiter zusammen.
        string alterFilter = _suche;
        _suche = "";
        if (!await OrtSuchen(q)) _suche = alterFilter;
    }

    // Namenstreffer liegen oft außerhalb des Ausschnitts; ohne den Sprung dorthin sah die Suche wirkungslos aus.
    private void TrefferZeigen(List<TourInfo> treffer)
    {
        StatusKurz(L.T("ue_treffer", treffer.Count));
        var punkte = treffer.SelectMany(t => t.Route).Select(p => SphericalMercator.FromLonLat(p.lon, p.lat)).ToList();
        AusschnittZeigen(punkte);
    }

    // Karte so weit herausziehen, dass alle Punkte zu sehen sind, auch über dem offenen Fenster.
    private void AusschnittZeigen(List<(double x, double y)> punkte)
    {
        if (punkte.Count == 0) return;
        _folgen = false;   // wie beim Sprung zu einem Ort
        KompassIconAktualisieren();
        double x0 = punkte.Min(p => p.x), x1 = punkte.Max(p => p.x), y0 = punkte.Min(p => p.y), y1 = punkte.Max(p => p.y);
        double rand = Math.Max(Math.Max(x1 - x0, y1 - y0) * 0.1, 200);
        double unten = _sheetOffen ? y1 - y0 + 2 * rand : 0;   // das offene Fenster verdeckt die untere Hälfte
        _map.Navigator.ZoomToBox(new MRect(x0 - rand, y0 - rand - unten, x1 + rand, y1 + rand));
    }

    // Ortssuche (Geocoding) → Karte dorthin zentrieren, Umkreis-Mittelpunkt setzen, Touren neu filtern.
    // Gibt true zurück, wenn ein Ort gefunden und angesprungen wurde.
    private async Task<bool> OrtSuchen(string q)
    {
        if (string.IsNullOrWhiteSpace(q)) return false;
        Status(L.T("ue_st_ort_suchen"));
        try
        {
            var treffer = await GeocodeService.SucheAsync(q);
            if (treffer.Count == 0) { StatusKurz(L.T("ue_st_ort_nicht_gefunden")); return false; }
            var o = treffer[0];
            var (x, y) = SphericalMercator.FromLonLat(o.Lon, o.Lat);
            _folgen = false;   // Sprung zum Ort NICHT von der GPS-Folge-Schleife zurückzentrieren lassen
            KompassIconAktualisieren();
            _map.Navigator.CenterOnAndZoomTo(new MPoint(x, y), Aufloesung(12));
            _zentrum = (o.Lat, o.Lon);
            MittelpunktSetzen(o.Name);
            UmkreisCheck.IsChecked = true;   // aktiviert Umkreis (CheckedChanged → Anwenden)
            Anwenden(L.T("ue_ort_gefunden", o.Name, _radiusKm));   // Status erst NACH dem Zeichnen setzen (kein Überschreiben)
            return true;
        }
        catch (Exception ex) { Debug.WriteLine(ex); StatusKurz(L.T("ue_st_ortssuche_fehlgeschlagen")); return false; }
    }

    // ---- Suchzeile ------------------------------------------------------------
    private void OnSuche(object? sender, TextChangedEventArgs e)
    {
        _suche = (e.NewTextValue ?? "").Trim();
        var meins = _suche;   // Debounce: erst nach 280 ms ohne weitere Eingabe filtern/zeichnen
        Dispatcher.Spaeter(TimeSpan.FromMilliseconds(280), () => { if (_suche == meins) Anwenden(); });
    }

    // Kompakter Suchmodus (Einst.KompakteSuche): ist er aktiv, zeigt der Peek statt des dauerhaft
    // sichtbaren Suchfelds nur ein Such-Symbol; ein Tipp darauf blendet das Suchfeld ein. Wird beim
    // Erscheinen der Seite angewandt, damit eine Änderung in den Einstellungen sofort greift.
    private void KompakteSucheAnwenden()
    {
        bool kompakt = Einst.KompakteSuche;
        Suchfeld.IsVisible = !kompakt;
        KompaktSuchBtn.IsVisible = kompakt;
    }

    // Tipp auf das Such-Symbol: Suchfeld einblenden (und fokussieren), Symbol ausblenden.
    private void OnKompaktSuche(object? sender, EventArgs e)
    {
        KompaktSuchBtn.IsVisible = false;
        Suchfeld.IsVisible = true;
        try { Suchfeld.Focus(); } catch (Exception ex) { Debug.WriteLine(ex); }
    }
}
