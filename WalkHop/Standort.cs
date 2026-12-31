namespace WalkHop;

/// <summary>Helfer für die Entfernungs-Zeile im Karten-Kontextmenü.</summary>
public static class Standort
{
    // Keine eigene Haversine-Implementierung mehr (Duplikat) – intern auf NavGeo.Haversine
    // umgestellt; Signatur bleibt für die Aufrufer unverändert.
    public static double MeterDist(double lat1, double lon1, double lat2, double lon2)
        => NavGeo.Haversine(lat1, lon1, lat2, lon2);

    /// <summary>Kontextmenü-Zeile „📏 Entfernung: 450 m", gemessen vom aktuellen GPS-Standort. Ohne GPS zählt der
    /// Ersatz-Standort (Einstellungen → Karte), dann steht er dabei: „… (von Brandenburger Tor)“.</summary>
    public static string EntfernungZeile(double zielLat, double zielLon, (double lat, double lon)? gps)
    {
        var (vonLat, vonLon) = gps ?? (Einst.StandardLat, Einst.StandardLng);
        double m = MeterDist(zielLat, zielLon, vonLat, vonLon);
        string e = m < 1000 ? $"{System.Math.Round(m)} m" : $"{m / 1000:0.0} km";
        return gps != null ? L.T("entfernung_zeile", e) : L.T("entfernung_zeile_von", e, StandardnameAnzeige(Einst.StandardName));
    }

    /// <summary>Übersetzt die bekannten, intern (deutsch) gespeicherten Standardpunkt-Namen für die
    /// Anzeige; ein eigener (frei benannter) Punkt bleibt unverändert.</summary>
    public static string StandardnameAnzeige(string gespeichert) => gespeichert switch
    {
        "Berlin Mitte" => L.T("standardname_berlin"),
        "eigener Punkt" => L.T("standardname_eigener"),
        _ => gespeichert,
    };
}
