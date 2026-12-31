using Mapsui.Styles;
using SkiaSharp;

namespace WalkHop;

/// <summary>Markierung des Ziels auf der Navigationskarte: rote Nadel, wie man sie von Google Maps kennt, mit der Zielfahne
/// aus der Routenvorschau in der Mitte. Einmal gezeichnet, immer gleich groß und aufrecht.</summary>
public static class ZielNadel
{
    private const int Dichte = 3;                       // Bildpunkte je Karten-Pixel, damit sie auf dem Handy scharf ist
    private const int Breite = 40 * Dichte, Hoehe = 46 * Dichte;
    private static readonly SKColor Rot = new(0xe2, 0x23, 0x1a);   // Rot der App (MainPage.Rot)

    private static readonly object _sperre = new();
    private static int _bitmapId = -1;

    /// <summary>Das Bild ist doppelt so hoch wie die Nadel: Ihre Spitze liegt genau in der Mitte, also auf dem Ziel, ohne
    /// Versatz und bei jeder Drehung der Karte.</summary>
    internal static byte[] Png()
    {
        using var bild = new SKBitmap(Breite, 2 * Hoehe);
        using (var c = new SKCanvas(bild))
        {
            c.Clear(SKColors.Transparent);
            using var schatten = new SKPaint { Color = SKColors.Black.WithAlpha(70), IsAntialias = true };
            c.DrawOval(60, Hoehe, 15, 5, schatten);

            using var tropfen = SKPath.ParseSvgPathData("M60 137 C56 114 20 90 20 46 A40 40 0 0 1 100 46 C100 90 64 114 60 137 Z");
            using var rot = new SKPaint { Color = Rot, IsAntialias = true };
            using var rand = new SKPaint
            { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 8, StrokeJoin = SKStrokeJoin.Round };
            c.DrawPath(tropfen, rand);
            c.DrawPath(tropfen, rot);

            using var weiss = new SKPaint { Color = SKColors.White, IsAntialias = true };
            c.DrawCircle(60, 46, 28, weiss);

            using var fahne = SKPath.ParseSvgPathData("M50 29 H78 L71 38 L78 47 H50 Z");
            c.DrawPath(fahne, rot);
            using var stange = new SKPaint
            { Color = Rot, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 5, StrokeCap = SKStrokeCap.Round };
            c.DrawLine(50, 29, 50, 65, stange);
        }
        using var fertig = SKImage.FromBitmap(bild);
        using var png = fertig.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    public static SymbolStyle Stil() => new()
    {
        BitmapId = BitmapId(),
        SymbolScale = 1.0 / Dichte,
        RotateWithMap = false,
        Fill = null, Outline = null,   // sonst liegt Mapsuis Standardkreis hinter dem Bild
    };

    private static int BitmapId()
    {
        lock (_sperre)
        {
            if (_bitmapId < 0) _bitmapId = BitmapRegistry.Instance.Register(new MemoryStream(Png()), "walkhop_zielnadel");
            return _bitmapId;
        }
    }
}
