using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Styles;
using NetTopologySuite.Geometries;

namespace WalkHop;

public partial class MainPage
{
    // ---- Gepunktete Linie bis zum Anfang der Route ---------------------------
    // Kennt der Router am Standort keinen Weg, beginnt die Route erst am nächsten Weg. Die Lücke zeigt eine gepunktete
    // Luftlinie („mach eine gepunktete Linie bis zu dem Punkt, wo du einen Weg hast", Edgar, 30.12.2026).
    private readonly Anmarsch _anmarsch = new();
    private MemoryLayer _anmarschLayer = null!;
    /// <summary>Punkt, von dem aus die liegende Route angefragt wurde; null bei festen Routen (Tour, umgekehrt).</summary>
    private (double lat, double lon)? _anfrageStart;

    private MemoryLayer AnmarschEbene() => _anmarschLayer = new MemoryLayer("Anmarsch") { Style = null };

    // Neue Route liegt: Abstand vom Startpunkt der Anfrage bestimmen und die Lücke zeigen.
    private void AnmarschBeginnen(List<(double lat, double lon)> route)
    {
        if (_anfrageStart is not { } von) { AnmarschEnde(); return; }
        double abstand = NavGeo.Haversine(von.lat, von.lon, route[0].lat, route[0].lon);
        _anmarsch.Neu(abstand);
        if (_anmarsch.Laeuft) Meldung.Notiz("NAV", $"Kein Weg am Start: Route beginnt {abstand:0} m entfernt");
        AnmarschZeichnen(von.lat, von.lon);
    }

    // Während der Fahrt: Linie vom aktuellen Standort nachführen, bis die Route erreicht ist.
    private void AnmarschZeichnen(double lat, double lon)
    {
        if (!_anmarsch.Laeuft || _navPunkte == null || _navPunkte.Count == 0)
        {
            if (!_anmarschLayer.Features.Any()) return;
            _anmarschLayer.Features = new List<IFeature>();
            _anmarschLayer.DataHasChanged();
            return;
        }
        _anmarschLayer.Features = GepunkteteLinie((lat, lon), _navPunkte[0]);
        _anmarschLayer.DataHasChanged();
    }

    // Luftlinie ohne Weg, am Anfang wie am Ende der Route (MainPage.Ziel.cs) gleich: weißer Rand, Punkte in Routenfarbe.
    private List<IFeature> GepunkteteLinie((double lat, double lon) von, (double lat, double lon) nach)
    {
        var (x1, y1) = ZuMercator(von.lat, von.lon);
        var (x2, y2) = ZuMercator(nach.lat, nach.lon);
        var linie = new[] { new Coordinate(x1, y1), new Coordinate(x2, y2) };
        return new List<IFeature> { Gepunktet(linie, "#ffffff", 11), Gepunktet(linie, RouteFarbeHex, 7) };
    }

    private void AnmarschEnde()
    {
        _anfrageStart = null;
        _anmarsch.Aus();
        AnmarschZeichnen(0, 0);
    }

    // Runde Punkte: Striche fast ohne Länge mit runden Enden. Mapsui nimmt die Strichlängen mal der Breite, darum durch
    // die Breite geteilt: So liegen Rand und Punkt genau übereinander.
    private static GeometryFeature Gepunktet(Coordinate[] linie, string farbe, float breite)
    {
        var f = new GeometryFeature { Geometry = new LineString(linie) };
        f.Styles.Add(new VectorStyle
        {
            Line = new Pen(Mapsui.Styles.Color.FromString(farbe), breite)
            {
                PenStyle = PenStyle.UserDefined,
                DashArray = new[] { 0.7f / breite, 15f / breite },
                PenStrokeCap = PenStrokeCap.Round,
            },
        });
        return f;
    }
}
