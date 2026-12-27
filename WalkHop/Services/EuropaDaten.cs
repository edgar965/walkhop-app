using System.IO.Compression;
using System.Text;

namespace WalkHop;

public enum EuropaArt : byte { LandGrob, LandFein, See, Grenze, Strasse, Ort }

/// <summary>Eine Fläche oder Linie: Ringe mit abwechselnd x, y im Web-Mercator-Einheitsquadrat (0..1, y nach
/// unten), dazu das umschließende Rechteck.</summary>
public sealed record EuropaForm(EuropaArt Art, int Stufe, float[][] Ringe, float MinX, float MinY, float MaxX, float MaxY);

/// <summary>Ein Ort; <c>AbZoom</c> = Zoomstufe, ab der er erscheint. Reihenfolge in der Datei = Wichtigkeit.</summary>
public sealed record EuropaOrt(string Name, int AbZoom, float X, float Y);

/// <summary>Liest die mitgelieferte grobe Grundkarte (europakarte.dat, gebaut von tools/europakarte_bauen.py,
/// dort steht das Format). MAUI-frei.</summary>
public sealed class EuropaDaten
{
    private const double Einheit = 10_000;

    public List<EuropaForm> Formen { get; } = new();
    public List<EuropaOrt> Orte { get; } = new();

    public static EuropaDaten Lies(Stream gepackt)
    {
        using var gz = new GZipStream(gepackt, CompressionMode.Decompress);
        using var puffer = new MemoryStream();
        gz.CopyTo(puffer);
        return Zerlege(puffer.ToArray());
    }

    public static (float x, float y) Mercator(double lon, double lat)
    {
        double b = Math.Clamp(lat, -85.05, 85.05) * Math.PI / 180;
        return ((float)((lon + 180) / 360),
                (float)((1 - Math.Log(Math.Tan(b) + 1 / Math.Cos(b)) / Math.PI) / 2));
    }

    private static EuropaDaten Zerlege(byte[] d)
    {
        if (d.Length < 4 || Encoding.ASCII.GetString(d, 0, 4) != "EUK1")
            throw new InvalidDataException("europakarte.dat: unbekanntes Format");
        var aus = new EuropaDaten();
        int i = 4;
        while (i < d.Length)
        {
            var art = (EuropaArt)d[i++];
            int stufe = d[i++];
            if (art == EuropaArt.Ort)
            {
                int n = Zahl(d, ref i);
                var name = Encoding.UTF8.GetString(d, i, n);
                i += n;
                var (x, y) = Mercator(Differenz(d, ref i) / Einheit, Differenz(d, ref i) / Einheit);
                aus.Orte.Add(new EuropaOrt(name, stufe, x, y));
            }
            else aus.Formen.Add(Form(art, stufe, d, ref i));
        }
        return aus;
    }

    private static EuropaForm Form(EuropaArt art, int stufe, byte[] d, ref int i)
    {
        var ringe = new float[Zahl(d, ref i)][];
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int r = 0; r < ringe.Length; r++)
        {
            var ring = new float[Zahl(d, ref i) * 2];
            int lon = 0, lat = 0;
            for (int k = 0; k < ring.Length; k += 2)
            {
                lon += Differenz(d, ref i);
                lat += Differenz(d, ref i);
                var (x, y) = Mercator(lon / Einheit, lat / Einheit);
                ring[k] = x;
                ring[k + 1] = y;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            ringe[r] = ring;
        }
        return new EuropaForm(art, stufe, ringe, x0, y0, x1, y1);
    }

    private static int Zahl(byte[] d, ref int i)
    {
        int wert = 0, schub = 0;
        while (true)
        {
            byte b = d[i++];
            wert |= (b & 127) << schub;
            if (b < 128) return wert;
            schub += 7;
        }
    }

    private static int Differenz(byte[] d, ref int i)
    {
        int z = Zahl(d, ref i);
        return (z >> 1) ^ -(z & 1);
    }
}
