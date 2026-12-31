using Mapsui.Layers;
using Mapsui.Styles;

namespace WalkHop;

public partial class MainPage
{
    // ---- Wählbare Farben (Einstellungen → Benutzeroberfläche) -----------------
    // Richtungspfeil und gepunktete Enden nutzen dieselbe Farbe wie die Route, damit sie dazugehören.
    private static string RouteFarbeHex => Kartenfarbe.Route.Hex;

    private (string route, string alternative) _farbenJetzt;   // womit die Route gerade gezeichnet ist

    /// <summary>Bei der Rückkehr auf die Karte: übernimmt Farben, die in den Einstellungen geändert wurden.</summary>
    private void FarbenAnwenden()
    {
        PositionZeichnen();
        var farben = (RouteFarbeHex, Kartenfarbe.Alternative.Hex);
        if (farben == _farbenJetzt) return;
        _farbenJetzt = farben;
        if (_navPunkte == null) return;
        if (_vorschlaege.Count > 0) { VorschlaegeZeichnen(fit: false); VorschlagChipsAktualisieren(); }
        else ZeichneRoute(_navPunkte, fitKamera: false);
        PunkteUmfaerben(_anmarschLayer);
        PunkteUmfaerben(_zielwegLayer);
        if (_navAktiv) RichtungPfeilAktualisieren(_letztEntlang, erzwingen: true);
    }

    // Die gepunkteten Linien behalten ihren Verlauf; nur die Punkte über dem weißen Rand bekommen die neue Farbe.
    private static void PunkteUmfaerben(MemoryLayer ebene)
    {
        foreach (var stil in ebene.Features.Skip(1).SelectMany(f => f.Styles).OfType<VectorStyle>())
            if (stil.Line is { } linie) linie.Color = KarteHelfer.Farbe(RouteFarbeHex);
        ebene.DataHasChanged();
    }
}
