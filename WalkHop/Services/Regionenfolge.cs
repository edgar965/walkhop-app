namespace WalkHop;

/// <summary>Reihenfolge der Liste „Region laden“: erst die Regionen am Standort, dann die übrigen nach Entfernung, ganze
/// Länder am Ende (Edgar, 31.12.2026). Ausnahme: Wer in einem Land steht, für das es keine Region gibt (Wien), sieht
/// dieses Land zuerst, sonst stünde es unter fast vierzig deutschen Regionen.</summary>
public static class Regionenfolge
{
    public static List<KartenRegion> Sortiert(IReadOnlyCollection<KartenRegion> regionen, double lat, double lon)
    {
        bool regionHier = regionen.Any(r => !r.IstLand && Enthaelt(r, lat, lon));
        return regionen
            .OrderBy(r => Enthaelt(r, lat, lon) && !(r.IstLand && regionHier) ? 0 : r.IstLand ? 2 : 1)
            .ThenBy(r => Abstand(r, lat, lon)).ToList();
    }

    public static bool Enthaelt(KartenRegion r, double lat, double lon) =>
        lat >= r.MinLat && lat <= r.MaxLat && lon >= r.MinLon && lon <= r.MaxLon;

    private static double Abstand(KartenRegion r, double lat, double lon)
    {
        double dx = (r.MitteLon - lon) * Math.Cos(lat * Math.PI / 180), dy = r.MitteLat - lat;
        return dx * dx + dy * dy;
    }
}
