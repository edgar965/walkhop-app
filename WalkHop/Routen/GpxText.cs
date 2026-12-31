using System.Globalization;
using System.Security;
using System.Text;

namespace WalkHop;

/// <summary>Eine Route als GPX 1.1, um sie mit anderen Apps zu teilen. MAUI-frei, damit das Test-Projekt die Klasse
/// einbinden kann.</summary>
public static class GpxText
{
    public static string Schreiben(string name, IEnumerable<IReadOnlyList<SpurPunkt>> teile)
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<gpx version=\"1.1\" creator=\"WalkHop\" xmlns=\"http://www.topografix.com/GPX/1/1\">\n");
        sb.Append(ci, $"<trk><name>{SecurityElement.Escape(name)}</name>\n");
        foreach (var teil in teile)
        {
            // Aus alten Aufnahmen haben alle Punkte dieselbe Zeit. Als GPX wäre das falsch, also dann ohne Zeit.
            bool zeiten = teil.Count > 1 && teil[^1].Zeit > teil[0].Zeit;
            sb.Append("<trkseg>\n");
            foreach (var p in teil)
            {
                sb.Append(ci, $"<trkpt lat=\"{p.Lat:0.######}\" lon=\"{p.Lon:0.######}\">");
                if (zeiten) sb.Append(ci, $"<time>{DateTimeOffset.FromUnixTimeSeconds(p.Zeit):yyyy-MM-ddTHH:mm:ssZ}</time>");
                sb.Append("</trkpt>\n");
            }
            sb.Append("</trkseg>\n");
        }
        return sb.Append("</trk></gpx>\n").ToString();
    }
}
