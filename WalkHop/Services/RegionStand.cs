using BruTile.Cache;
using BruTile.Web;

namespace WalkHop;

/// <summary>Was von einer Region schon auf dem Gerät liegt. Gezählt werden die Kacheldateien selbst, nicht der
/// Paket-Index: Der kennt einen Download nicht, der mit der App beendet wurde (Edgar, 27.12.2026).</summary>
/// <param name="AusDateien">Fertige Kartendateien (<see cref="KartenRegion.Karte"/>): Da fehlt nie eine einzelne Kachel.</param>
public record RegionStand(int Geladen, int Gesamt, bool NetzFehlt, bool AusDateien = false)
{
    // Einzelne Kacheln gibt es beim Kartendienst nicht; ab diesem Anteil gilt die Karte als vollständig.
    public const double VollstaendigAb = 0.95;

    public bool KarteVollstaendig => Reicht(Geladen, Gesamt, AusDateien);
    public bool Vollstaendig => KarteVollstaendig && !NetzFehlt;

    /// <summary>Gilt die Karte mit so vielen Kacheln als vollständig?</summary>
    public static bool Reicht(int da, int gesamt, bool ausDateien) =>
        gesamt > 0 && da >= (ausDateien ? gesamt : gesamt * VollstaendigAb);

    public static RegionStand Pruefen(KartenRegion r, int stufe, HttpTileSource quelle)
    {
        bool netzFehlt = OfflineManager.Netz(r) is { } netz && !RoutingSpeicher.Aktuell(r, netz);
        if (r.Karte != null)
            return new RegionStand(KartenAblage.Geladen(r, stufe), r.Karte.Bis(stufe).Sum(t => t.Kacheln), netzFehlt, AusDateien: true);
        if (quelle.PersistentCache is not FileCache cache) return new RegionStand(0, 0, netzFehlt);

        int geladen = 0, gesamt = 0;
        foreach (var info in OfflineGebiet.Von(r, stufe).Kacheln(quelle.Schema))
        {
            gesamt++;
            if (File.Exists(cache.GetFileName(info.Index))) geladen++;
        }
        return new RegionStand(geladen, gesamt, netzFehlt);
    }
}
