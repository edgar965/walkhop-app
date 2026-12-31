using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using NetTopologySuite.Geometries;

namespace WalkHop;

public partial class MainPage
{
    // ---- Ziel: Nadel und gepunktete Linie vom letzten Weg bis dorthin ---------
    // Führt kein Weg bis zum Ziel, endet die Route am nächsten Weg. Die Navigation läuft dahinter weiter, bis man
    // wirklich am Ziel steht („bis zu dem tatsächlichen Ziel", Edgar, 31.12.2026).
    private readonly Zielweg _zielweg = new();
    private MemoryLayer _zielwegLayer = null!, _zielLayer = null!;

    // Ort oder Adresse des Ziels (kommt oft erst nach der Route) und Länge mit Dauer.
    private string? _zielName;
    private string _zielInfo = "";

    private void ZielZeileSetzen()
    {
        var text = string.Join(" · ", new[] { _zielName, _zielInfo }.Where(t => !string.IsNullOrEmpty(t)));
        ZielLabel.Text = text.Length > 0 ? text : L.T("ziel");
    }

    private MemoryLayer ZielwegEbene() => _zielwegLayer = new MemoryLayer("Zielweg") { Style = null };

    private MemoryLayer ZielEbene() => _zielLayer = new MemoryLayer("Ziel") { Style = null };

    private double LuftlinieZumZiel(double lat, double lon)
        => _navZiel is { } z ? NavGeo.Haversine(lat, lon, z.lat, z.lon) : double.MaxValue;

    /// <summary>Länge und Dauer samt dem Stück ohne Weg am Ende.</summary>
    private (double km, double minuten) MitZielweg(RouteErgebnis r)
    {
        if (_navZiel == null || r.Punkte.Count == 0) return (r.Km, r.Minuten);
        double meter = Zielweg.Zaehlt(LuftlinieZumZiel(r.Punkte[^1].lat, r.Punkte[^1].lon));
        return (r.Km + meter / 1000, r.Minuten + Zielweg.Minuten(meter));
    }

    // Neue Route liegt: Nadel setzen und die Lücke am Ende zeigen. Liefert die Manöver, die dafür gelten: Endet die Route
    // vor dem Ziel, sagte der Router dort sonst „Sie haben Ihr Ziel erreicht" an.
    private List<Manoever> ZielBeginnen(List<(double lat, double lon)> route, List<Manoever> manoever)
    {
        _zielweg.Neu(_navZiel == null ? 0 : LuftlinieZumZiel(route[^1].lat, route[^1].lon));
        if (_zielweg.Sichtbar) Meldung.Notiz("NAV", $"Kein Weg am Ziel: Route endet {_zielweg.Luecke:0} m davor");
        if (_navZiel is { } z)
        {
            var (x, y) = ZuMercator(z.lat, z.lon);
            var nadel = new GeometryFeature { Geometry = new NetTopologySuite.Geometries.Point(x, y) };
            nadel.Styles.Add(ZielNadel.Stil());
            _zielLayer.Features = new List<IFeature> { nadel };
            _zielLayer.DataHasChanged();
        }
        ZielwegZeichnen(route[^1].lat, route[^1].lon);
        return _zielweg.Weiter ? manoever.Where(m => m.Typ is not (4 or 5 or 6)).ToList() : manoever;   // 4–6 = Ziel erreicht
    }

    // Linie vom Ende der Route, auf dem letzten Stück vom aktuellen Standort aus.
    private void ZielwegZeichnen(double lat, double lon)
    {
        if (!_zielweg.Sichtbar || _navZiel is not { } z)
        {
            if (!_zielwegLayer.Features.Any()) return;
            _zielwegLayer.Features = new List<IFeature>();
        }
        else _zielwegLayer.Features = GepunkteteLinie((lat, lon), z);
        _zielwegLayer.DataHasChanged();
    }

    // Neuer Standort während der Navigation: Beginnt hier das Stück ohne Weg?
    private void ZielwegPruefen(double lat, double lon, double rest, double abstand, double direkt)
    {
        if (_zielweg.Beginnt(rest, abstand, direkt, ZielRadiusMeter, RerouteSchwelleMeter))
        {
            _anmarsch.Aus();
            Meldung.Notiz("NAV", $"Ende des Weges, noch {direkt:0} m Luftlinie bis zum Ziel");
            // Wer vorher querfeldein abkürzt, war nicht am Ende des Weges: Dann stimmt die Ansage nicht.
            if (!NaviLogik.IstAbseitsRoute(abstand, RerouteSchwelleMeter))
            {
                if (Einst.Ton) Sprich(NaviText("ansage_weg_endet", $"{Math.Round(direkt / 10) * 10:0}"));
                Status(L.T("st_weg_endet", FmtKm(direkt)), autoAus: true);
            }
        }
        if (_zielweg.Laeuft) ZielwegZeichnen(lat, lon);
    }

    private void ZielEnde()
    {
        _zielweg.Aus();
        ZielwegZeichnen(0, 0);
        if (!_zielLayer.Features.Any()) return;
        _zielLayer.Features = new List<IFeature>();
        _zielLayer.DataHasChanged();
    }
}
