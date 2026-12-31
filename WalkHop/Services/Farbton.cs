namespace WalkHop;

/// <summary>Hellere und dunklere Töne einer Farbe „#rrggbb“ (ohne MAUI, damit testbar).</summary>
public static class Farbton
{
    /// <summary>Mischt mit Weiß: 0 lässt die Farbe, 1 ergibt Weiß.</summary>
    public static string Heller(string hex, double anteil) => Mischen(hex, 255, anteil);

    /// <summary>Mischt mit Schwarz: 0 lässt die Farbe, 1 ergibt Schwarz.</summary>
    public static string Dunkler(string hex, double anteil) => Mischen(hex, 0, anteil);

    private static string Mischen(string hex, int ziel, double anteil)
    {
        int rgb = Convert.ToInt32(hex.TrimStart('#'), 16);
        int Kanal(int verschiebung)
        {
            int wert = (rgb >> verschiebung) & 0xff;
            return (int)Math.Round(wert + (ziel - wert) * Math.Clamp(anteil, 0, 1));
        }
        return $"#{Kanal(16):x2}{Kanal(8):x2}{Kanal(0):x2}";
    }
}
