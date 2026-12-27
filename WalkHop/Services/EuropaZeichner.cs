using SkiaSharp;

namespace WalkHop;

/// <summary>Zeichnet Kacheln der groben Grundkarte (Küsten, Grenzen, große Straßen, Städte) auf dem Gerät.
/// Darum ist sie auf jeder Zoomstufe scharf und die App bringt nur eine kleine Datei mit. MAUI-frei.</summary>
public sealed class EuropaZeichner
{
    // Doppelte Auflösung, sonst wirken Schrift und Linien auf dem Handy unscharf.
    private const int Pixel = 512;
    private const float Kachel = 256;
    // Ab dieser Zoomstufe die feinen Küsten; sie gibt es nur für Europa.
    private const int FeinAb = 5;

    private sealed record Farben(string Meer, string Land, string Grenze, string Strasse, string Schrift, string Rand);
    private static readonly Farben Hell = new("#aad3df", "#f2efe9", "#a58bb8", "#e3a765", "#333333", "#ffffff");
    private static readonly Farben Dunkel = new("#0f1b26", "#22282d", "#75638a", "#6b5538", "#cfcfcf", "#101418");

    private readonly EuropaDaten _daten;
    private readonly Farben _farben;
    private readonly SKRect _europa;   // Ausschnitt mit feinen Küsten, Einheitsquadrat
    private readonly Dictionary<int, List<(EuropaOrt ort, SKRect feld)>> _beschriftung = new();

    public EuropaZeichner(EuropaDaten daten, bool dunkel)
    {
        _daten = daten;
        _farben = dunkel ? Dunkel : Hell;
        // Wie EUROPA in tools/europakarte_bauen.py
        var (x0, y0) = EuropaDaten.Mercator(-32, 72);
        var (x1, y1) = EuropaDaten.Mercator(45, 27);
        _europa = new SKRect(x0, y0, x1, y1);
    }

    public byte[] Png(int zoom, int spalte, int zeile)
    {
        using var bild = new SKBitmap(Pixel, Pixel);
        using (var c = new SKCanvas(bild))
        {
            c.Clear(SKColor.Parse(_farben.Meer));
            c.Scale(Pixel / Kachel);
            var k = new Ausschnitt(zoom, spalte, zeile);
            Land(c, k);
            if (zoom >= 4) Flaechen(c, k, EuropaArt.See, _farben.Meer);
            Linien(c, k, EuropaArt.Grenze, 1, _farben.Grenze, zoom < 6 ? 0.8f : 1.4f);
            if (zoom >= 7) Linien(c, k, EuropaArt.Strasse, 1, _farben.Strasse, zoom < 10 ? 0.7f : 1.6f, genau: true);
            if (zoom >= 5) Linien(c, k, EuropaArt.Strasse, 0, _farben.Strasse, zoom < 7 ? 0.7f : zoom < 10 ? 1.5f : 3f, genau: true);
            Orte(c, k);
        }
        using var daten = bild.Encode(SKEncodedImageFormat.Png, 90);
        return daten.ToArray();
    }

    /// <summary>Lage einer Kachel und Umrechnung vom Einheitsquadrat in ihre Bildpunkte.</summary>
    private readonly struct Ausschnitt
    {
        public readonly int Zoom;
        private readonly double _mass, _x, _y;

        public Ausschnitt(int zoom, int spalte, int zeile)
        {
            Zoom = zoom;
            _mass = Math.Pow(2, zoom) * Kachel;
            _x = spalte * (double)Kachel;
            _y = zeile * (double)Kachel;
        }

        public SKPoint Punkt(float x, float y) => new((float)(x * _mass - _x), (float)(y * _mass - _y));

        public SKRect Rechteck(SKRect r)
        {
            SKPoint a = Punkt(r.Left, r.Top), b = Punkt(r.Right, r.Bottom);
            return new SKRect(a.X, a.Y, b.X, b.Y);
        }

        public bool Trifft(EuropaForm f)
        {
            var r = Rechteck(new SKRect(f.MinX, f.MinY, f.MaxX, f.MaxY));
            return r.Right >= -4 && r.Bottom >= -4 && r.Left <= Kachel + 4 && r.Top <= Kachel + 4;
        }
    }

    private void Land(SKCanvas c, Ausschnitt k)
    {
        if (k.Zoom < FeinAb) { Flaechen(c, k, EuropaArt.LandGrob, _farben.Land); return; }
        c.Save();
        c.ClipRect(k.Rechteck(_europa), SKClipOperation.Difference);
        Flaechen(c, k, EuropaArt.LandGrob, _farben.Land);
        c.Restore();
        Flaechen(c, k, EuropaArt.LandFein, _farben.Land);
    }

    private void Flaechen(SKCanvas c, Ausschnitt k, EuropaArt art, string farbe)
    {
        using var stift = new SKPaint { Color = SKColor.Parse(farbe), IsAntialias = true, Style = SKPaintStyle.Fill };
        foreach (var f in _daten.Formen)
        {
            if (f.Art != art || !k.Trifft(f)) continue;
            using var pfad = Pfad(f, k, true);
            c.DrawPath(pfad, stift);
        }
    }

    private void Linien(SKCanvas c, Ausschnitt k, EuropaArt art, int stufe, string farbe, float breite, bool genau = false)
    {
        using var stift = new SKPaint
        {
            Color = SKColor.Parse(farbe), IsAntialias = true, Style = SKPaintStyle.Stroke,
            StrokeWidth = breite, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round,
        };
        foreach (var f in _daten.Formen)
        {
            if (f.Art != art || (genau ? f.Stufe != stufe : f.Stufe > stufe) || !k.Trifft(f)) continue;
            using var pfad = Pfad(f, k, false);
            c.DrawPath(pfad, stift);
        }
    }

    private static SKPath Pfad(EuropaForm f, Ausschnitt k, bool zu)
    {
        var pfad = new SKPath { FillType = SKPathFillType.EvenOdd };
        foreach (var ring in f.Ringe)
        {
            for (int i = 0; i < ring.Length; i += 2)
            {
                var p = k.Punkt(ring[i], ring[i + 1]);
                if (i == 0) pfad.MoveTo(p); else pfad.LineTo(p);
            }
            if (zu) pfad.Close();
        }
        return pfad;
    }

    private void Orte(SKCanvas c, Ausschnitt k)
    {
        if (k.Zoom < 3) return;
        using var schrift = Schrift();
        using var rand = Schrift();
        rand.Color = SKColor.Parse(_farben.Rand);
        rand.Style = SKPaintStyle.Stroke;
        rand.StrokeWidth = 2.5f;
        foreach (var (ort, feld) in Beschriftung(k.Zoom))
        {
            var p = k.Punkt(ort.X, ort.Y);
            var r = feld;
            r.Offset(p);
            if (r.Right < 0 || r.Bottom < 0 || r.Left > Kachel || r.Top > Kachel) continue;
            rand.TextSize = schrift.TextSize = Groesse(ort);
            c.DrawCircle(p, 3, rand);
            c.DrawCircle(p, 2, schrift);
            c.DrawText(ort.Name, p.X + 5, p.Y + 4, rand);
            c.DrawText(ort.Name, p.X + 5, p.Y + 4, schrift);
        }
    }

    private SKPaint Schrift() => new() { Color = SKColor.Parse(_farben.Schrift), IsAntialias = true };

    private static float Groesse(EuropaOrt ort) => ort.AbZoom <= 4 ? 13 : 11;

    // Welche Orte auf einer Zoomstufe einen Namen bekommen, wird einmal für die ganze Karte entschieden:
    // je Kachel entschieden, wären Namen an Kachelgrenzen abgeschnitten.
    private List<(EuropaOrt ort, SKRect feld)> Beschriftung(int zoom)
    {
        lock (_beschriftung)
        {
            if (_beschriftung.TryGetValue(zoom, out var fertig)) return fertig;
            double mass = Math.Pow(2, zoom) * Kachel;
            using var schrift = Schrift();
            var belegt = new List<(double x0, double y0, double x1, double y1)>();
            var aus = new List<(EuropaOrt, SKRect)>();
            foreach (var ort in _daten.Orte)
            {
                if (ort.AbZoom > zoom) continue;
                schrift.TextSize = Groesse(ort);
                var feld = new SKRect(-5, -11, 9 + schrift.MeasureText(ort.Name), 9);
                double x = ort.X * mass, y = ort.Y * mass;
                var b = (x0: x + feld.Left, y0: y + feld.Top, x1: x + feld.Right, y1: y + feld.Bottom);
                if (belegt.Any(a => a.x0 < b.x1 && b.x0 < a.x1 && a.y0 < b.y1 && b.y0 < a.y1)) continue;
                belegt.Add(b);
                aus.Add((ort, feld));
            }
            return _beschriftung[zoom] = aus;
        }
    }
}
