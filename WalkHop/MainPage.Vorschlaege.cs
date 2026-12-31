using System.Diagnostics;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Styles;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using NetTopologySuite.Geometries;

namespace WalkHop;

public partial class MainPage
{
    // ---- Routenvorschläge (Google-Stil) ------------------------------------
    // Bei „Navigation zu" werden bis zu drei Varianten berechnet und farbig auf der Karte gezeigt;
    // Antippen (Karte ODER Chip) wählt eine aus, „Start" navigiert die gewählte.
    // Die gewählte Variante hat die Farbe der Route, alle anderen die der Alternativen (bis 31.12.2026: blau,
    // violett und orange je Variante). Beide Farben stehen in den Einstellungen.
    private sealed record Vorschlag(RouteErgebnis Route, string Label);
    private List<Vorschlag> _vorschlaege = new();
    private int _vorschlagWahl;

    private string VorschlagFarbe(int i) => i == _vorschlagWahl ? RouteFarbeHex : Kartenfarbe.Alternative.Hex;

    /// <summary>Baut die Vorschlagsliste aus Hauptroute + ECHTEN Alternativen (Valhalla „alternates"):
    /// „Empfohlen" + bis zu zwei topologisch verschiedene Alternativen, Doubletten
    /// entfernt. Grund: Costing-Varianten (Offroad-%) liefern im Stadtgebiet fast immer dieselbe Route –
    /// die Alternativen des Routers sind der zuverlässige Weg zu 3 unterschiedlichen Vorschlägen.</summary>
    private List<Vorschlag> VorschlaegeAusRoute(RouteErgebnis haupt, List<RouteErgebnis> alternativen)
    {
        var liste = new List<Vorschlag>
        {
            new(haupt, L.T("vorschlag_einst")),
        };
        foreach (var a in alternativen)
        {
            if (liste.Count >= 3) break;
            if (a.Punkte.Count < 2 || liste.Any(v => NavGeo.RoutenAehnlich(v.Route, a))) continue;   // Doublette überspringen
            liste.Add(new Vorschlag(a, L.T("vorschlag_alt")));
        }
        return liste;
    }

    /// <summary>Wählt einen Vorschlag als (Vorschau-)Route: setzt ihn als Nav-Route und zeichnet alle
    /// Varianten neu (gewählte hervorgehoben). „Start" navigiert danach genau diese Route.</summary>
    private void VorschlagWaehlen(int i, bool fit)
    {
        if (i < 0 || i >= _vorschlaege.Count) return;
        _vorschlagWahl = i;
        var v = _vorschlaege[i];
        _navMinuten = v.Route.Minuten;
        var (km, minuten) = MitZielweg(v.Route);
        var ank = DateTime.Now.AddMinutes(minuten).ToString("HH:mm");
        NavStart(v.Route.Punkte, v.Route.Manoever,
            L.T("route_zusammenfassung", FmtKmVon(km), minuten), ank, fitKamera: fit, vorschlagModus: true);
        VorschlagChipsAktualisieren();
    }

    /// <summary>Zeichnet alle Vorschläge farbig in die Routen-Ebene: nicht gewählte dünn
    /// (darunter), die gewählte kräftig + oben. Optional wird die Kamera auf die gewählte Route gefittet.</summary>
    private void VorschlaegeZeichnen(bool fit)
    {
        if (_vorschlaege.Count == 0)
        { _routeLayer.Features = new List<IFeature>(); _routeLayer.DataHasChanged(); return; }
        var features = new List<IFeature>();
        for (int i = 0; i < _vorschlaege.Count; i++) if (i != _vorschlagWahl) VorschlagFeatures(features, i, false);
        VorschlagFeatures(features, _vorschlagWahl, true);   // gewählte zuletzt → oben
        _routeLayer.Features = features;
        _routeLayer.DataHasChanged();
        if (fit) KameraAufPunkte(_vorschlaege[_vorschlagWahl].Route.Punkte);
    }

    private void VorschlagFeatures(List<IFeature> features, int i, bool gewaehlt)
    {
        var pts = _vorschlaege[i].Route.Punkte;
        var coords = new Coordinate[pts.Count];
        for (int j = 0; j < pts.Count; j++)
        { var (x, y) = ZuMercator(pts[j].lat, pts[j].lon); coords[j] = new Coordinate(x, y); }
        var casing = new GeometryFeature { Geometry = new LineString(coords) };
        casing.Styles.Add(new VectorStyle { Line = new Pen(Mapsui.Styles.Color.FromString("#ffffff"), gewaehlt ? 11 : 8) });
        features.Add(casing);
        var line = new GeometryFeature { Geometry = new LineString(coords) };
        line.Styles.Add(new VectorStyle { Line = new Pen(KarteHelfer.Farbe(VorschlagFarbe(i)), gewaehlt ? 7 : 5) });
        features.Add(line);
    }

    /// <summary>Kamera auf eine Punktliste fitten (Bounding-Box + Rand), Ansicht um eine halbe Peek-Höhe
    /// nach oben schieben (die untere Schublade verdeckt sonst den Rand). Gemeinsam für Route + Vorschläge.</summary>
    private void KameraAufPunkte(List<(double lat, double lon)> pts)
    {
        if (pts.Count < 2) return;
        if (_anfrageStart is { } von) pts = [von, .. pts];   // die gepunkteten Linien gehören mit ins Bild
        if (_navZiel is { } ziel) pts = [.. pts, ziel];
        double minx = double.MaxValue, miny = double.MaxValue, maxx = double.MinValue, maxy = double.MinValue;
        foreach (var p in pts)
        {
            var (x, y) = ZuMercator(p.lat, p.lon);
            if (x < minx) minx = x; if (y < miny) miny = y;
            if (x > maxx) maxx = x; if (y > maxy) maxy = y;
        }
        double mx = (maxx - minx) * 0.15, my = (maxy - miny) * 0.15;
        if (mx <= 0) mx = 200; if (my <= 0) my = 200;
        _map.Navigator.ZoomToBox(new MRect(minx - mx, miny - my, maxx + mx, maxy + my));
        var vp = _map.Navigator.Viewport;
        if (vp.Resolution > 0 && vp.Height > 0)
        {
            double versatzPx = SheetPeek / 2.0 + 16;
            _map.Navigator.CenterOn(new MPoint(vp.CenterX, vp.CenterY - versatzPx * vp.Resolution));
        }
    }

    /// <summary>Nächstgelegener Vorschlag zu einem Geo-Punkt (Abstand zum Liniensegment), −1 wenn keiner
    /// in ~18 px Reichweite. Für die Antipp-Auswahl direkt auf der Karte.</summary>
    private int NaechsterVorschlag(double lat, double lon)
    {
        double res = _map.Navigator.Viewport.Resolution;
        if (res <= 0) return -1;
        double tol = res * Math.Cos(lat * Math.PI / 180) * 18;   // ~18 px in Meter
        int best = -1; double bestD = tol;
        for (int i = 0; i < _vorschlaege.Count; i++)
        {
            var pts = _vorschlaege[i].Route.Punkte;
            for (int j = 1; j < pts.Count; j++)
            {
                double d = NavGeo.DistanzZuSegment(lat, lon, pts[j - 1], pts[j]);
                if (d < bestD) { bestD = d; best = i; }
            }
        }
        return best;
    }

    // Kleine, antippbare Vorschlags-Chips (Farbe · Label · Zeit) in der Vorschau; nur bei >1 Variante.
    private void VorschlagChipsAktualisieren()
    {
        VorschlagChips.Children.Clear();
        if (_vorschlaege.Count <= 1 || _navAktiv) { VorschlagChips.IsVisible = false; return; }
        VorschlagChips.IsVisible = true;
        for (int i = 0; i < _vorschlaege.Count; i++)
        {
            int idx = i;
            var v = _vorschlaege[i];
            bool sel = i == _vorschlagWahl;
            var punkt = new Border
            {
                WidthRequest = 12, HeightRequest = 12, VerticalOptions = LayoutOptions.Center,
                BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb(VorschlagFarbe(i)), StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 6 },
            };
            var text = new Label
            {
                Text = $"{v.Label} · {FmtZeit(MitZielweg(v.Route).minuten)}", FontSize = 12, VerticalOptions = LayoutOptions.Center,
                FontAttributes = sel ? FontAttributes.Bold : FontAttributes.None,
                TextColor = Microsoft.Maui.Graphics.Color.FromArgb(sel ? "#0f172a" : "#475569"),
            };
            var zeile = new HorizontalStackLayout { Spacing = 6 };
            zeile.Add(punkt); zeile.Add(text);
            var chip = new Border
            {
                Margin = new Thickness(4), Padding = new Thickness(10, 6), Content = zeile,
                BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb(sel ? "#e2e8f0" : "#f8fafc"),
                StrokeThickness = sel ? 2 : 0,
                Stroke = sel ? Microsoft.Maui.Graphics.Color.FromArgb(VorschlagFarbe(i)) : Colors.Transparent,
                StrokeShape = new RoundRectangle { CornerRadius = 14 },
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => VorschlagWaehlen(idx, fit: false);
            chip.GestureRecognizers.Add(tap);
            VorschlagChips.Children.Add(chip);
        }
    }

    // Vorschläge verwerfen (Navigation gestartet/beendet oder anderer Routen-Flow) + Chips ausblenden.
    private void VorschlaegeVerwerfen()
    {
        _vorschlaege = new();
        _vorschlagWahl = 0;
        if (VorschlagChips != null) VorschlagChips.IsVisible = false;
    }
}
