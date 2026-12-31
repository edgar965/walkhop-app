using Mapsui.Layers;
using Mapsui.Projections;

namespace WalkHop;

/// <summary>Eine frühere Route, die auf der Karte erscheinen soll.</summary>
internal sealed record GezeigteRoute(string Titel, IReadOnlyList<IReadOnlyList<SpurPunkt>> Teile);

// Eine Route aus der Liste in den Einstellungen auf der Karte zeigen. Sie bleibt, bis man das ✕ der Pille antippt.
public partial class UebersichtPage
{
    /// <summary>Vor dem Wechsel auf „Karte" setzen; die Seite übernimmt sie beim Erscheinen.</summary>
    internal static GezeigteRoute? GeplanteRoute { get; set; }

    private readonly MemoryLayer _routeLayer = new("GezeigteRoute") { Style = null };
    private GezeigteRoute? _gezeigt;

    private void RouteUebernehmen()
    {
        if (GeplanteRoute is { } neu)
        {
            GeplanteRoute = null;
            _gezeigt = neu;
            RouteTitel.Text = neu.Titel;
            RoutePille.IsVisible = true;
            RouteZeichnen();
            AusschnittZeigen(neu.Teile.SelectMany(t => t).Select(p => SphericalMercator.FromLonLat(p.Lon, p.Lat)).ToList());
        }
        else if (_gezeigt != null) RouteZeichnen();   // die Farbe kann in den Einstellungen geändert worden sein
    }

    private void RouteZeichnen()
    {
        _routeLayer.Features = _gezeigt == null ? [] : KartenWeg.Zeichnen(_gezeigt.Teile, Kartenfarbe.Gewandert.Hex);
        _routeLayer.DataHasChanged();
    }

    private void OnRouteAusblenden(object? sender, EventArgs e)
    {
        _gezeigt = null;
        RoutePille.IsVisible = false;
        RouteZeichnen();
        _map.RefreshGraphics();
    }

    // Beim Zoomen kurz aus, wie die Touren.
    private void WegeSichtbar(bool an)
    {
        _tagesweg.Ebene.Enabled = an;
        _routeLayer.Enabled = an;
    }
}
