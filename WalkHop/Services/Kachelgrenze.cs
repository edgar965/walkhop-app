using System.Globalization;

namespace WalkHop;

/// <summary>Höchstens so viele Kartenbilder je Tag beim Herunterladen ganzer Gebiete. Die Bilder kommen von
/// OpenTopoMap, die belastende Massen-Downloads untersagen. Was schon auf dem Handy liegt, zählt nicht.
/// Gezählt am 28. und 31.12.2026 (Stufe 14 / Stufe 15): Lanzarote 840 / 3.190, Berlin 2.825 / 10.805, größte Region
/// 18.505 / 73.289. Mit 20.000 geht jede Region mit Stufe 14 an einem Tag, nur die größten mit Stufe 15 nicht.</summary>
/// <param name="lesen">Gespeicherter Stand „2026-12-31:1234“ oder leer.</param>
public sealed class Kachelgrenze(Func<string> lesen, Action<string> schreiben, Func<DateTime> jetzt,
                                 int jeTag = Kachelgrenze.JeTag)
{
    public const int JeTag = 20000;

    private string Heute => jetzt().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public int HeuteGeladen
    {
        get
        {
            var teile = lesen().Split(':');
            return teile.Length == 2 && teile[0] == Heute && int.TryParse(teile[1], out int n) ? n : 0;
        }
    }

    public bool Erreicht => HeuteGeladen >= jeTag;

    public void Zaehlen() => schreiben($"{Heute}:{(HeuteGeladen + 1).ToString(CultureInfo.InvariantCulture)}");
}
