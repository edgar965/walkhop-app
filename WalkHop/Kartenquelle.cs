namespace WalkHop;

/// <summary>Wem die Kartenbilder gehören: kurze Zeile auf der Karte und die Verweise dahinter. OpenStreetMap,
/// OpenTopoMap, Waymarked Trails und Mapbox verlangen die Nennung auf der Karte. Der Wortlaut ist der ihre.</summary>
public static class Kartenquelle
{
    private const string Mapbox = "© Mapbox © OpenStreetMap © Maxar";

    public static string Kurz(Kartenmodus m, bool wege = false)
    {
        var text = m switch
        {
            Kartenmodus.Satellit => Mapbox,
            Kartenmodus.Standard => L.T("quelle_standard"),
            _ => L.T("quelle_wandern"),
        };
        return wege ? text + " | " + L.T("quelle_wege") : text;
    }

    public static List<(string Name, string Url)> Verweise(Kartenmodus m, bool wege = false)
    {
        var liste = new List<(string, string)>();
        if (m == Kartenmodus.Satellit) liste.Add(("Mapbox", "https://www.mapbox.com/about/maps"));
        liste.Add(("OpenStreetMap", "https://www.openstreetmap.org/copyright"));
        if (m == Kartenmodus.Satellit)
        {
            liste.Add(("Maxar", "https://www.maxar.com/"));
            liste.Add(("Improve this map", "https://apps.mapbox.com/feedback/"));   // Wortlaut von Mapbox vorgeschrieben
        }
        if (m == Kartenmodus.Wandern) liste.Add(("OpenTopoMap", "https://opentopomap.org/about"));
        if (wege) liste.Add(("Waymarked Trails", "https://hiking.waymarkedtrails.org/#help-legal"));
        if (m == Kartenmodus.Wandern || wege)
            liste.Add(("CC-BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0/"));
        liste.Add(("Natural Earth", "https://www.naturalearthdata.com/"));
        return liste;
    }
}
