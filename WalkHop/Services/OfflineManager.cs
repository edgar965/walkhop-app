using BruTile;
using BruTile.Web;
using Mapsui;
using Mapsui.Projections;

namespace WalkHop;

/// <summary>Geschätzter Umfang eines Offline-Downloads (für die Anzeige vor dem Laden).</summary>
public record OfflineSchaetzung(int Kacheln, int Fotos, long Bytes);

/// <summary>Ergebnis eines Offline-Downloads.</summary>
/// <param name="Grenze">Für heute sind genug Kartenbilder geladen, der Rest geht morgen (<see cref="Kachelgrenze"/>).</param>
/// <param name="RoutingFehler">Das Straßennetz der Region ließ sich nicht laden; die Karte ist davon unberührt.</param>
/// <param name="Unvollstaendig">Von der Karte einer Region fehlt noch etwas.</param>
public record OfflineErgebnis(bool Ok, int Kacheln, int Fotos, long Bytes, string? Fehler = null, bool RoutingFehler = false,
    bool Grenze = false, bool Unvollstaendig = false);

/// <summary>Orchestriert das Offline-Speichern: lädt die Raster-Kacheln einer Region bzw. einer
/// Tour-Route + die zugehörigen verkleinerten Fotos und trägt das Paket in den Index ein.
/// Schätzungen (Kachel-/Fotozahl, Größe) für die Anzeige VOR dem Download.</summary>
public static class OfflineManager
{
    // Die höchste Stufe einer Region wählt der Nutzer (KartenRegion.Stufen). Touren: Streifen.
    public const int RegionMinZoom = 10;
    // Nur Notbremse: Die größte Region hat mit Stufe 15 73.289 Kacheln, mit Stufe 14 18.505 (gezählt
    // 28.12.2026). Mit 6.000 fehlte bei neun von elf Regionen ein Teil der Stufe 14, ohne dass die App es sagte.
    public const int MaxKachelnRegion = 100000;
    private const long FotoBytesSchaetzung = 60 * 1024;   // ~60 KB je mittlerem Foto
    private const double TourPuffer = 0.006;              // ~600 m Rand um das Rechteck der Tour
    private const double FotoNahMeter = 150;              // Fotos ≤ 150 m an der Route gelten als „entlang"

    // ---- Schätzungen ------------------------------------------------------
    public static OfflineSchaetzung SchaetzeRegion(KartenRegion r, int stufe, List<FotoPunkt> fotos)
    {
        var teile = r.Karte?.Bis(stufe);
        int kacheln = teile?.Sum(t => t.Kacheln) ?? OfflineKarte.KachelAnzahl(r.MinLon, r.MinLat, r.MaxLon, r.MaxLat,
            RegionMinZoom, stufe, MaxKachelnRegion);
        long karte = teile?.Sum(t => t.Groesse) ?? Kachelgroesse.Bytes(kacheln, stufe);
        int nFotos = fotos.Count(f => f.Id > 0 && InBbox(f, r.MinLon, r.MinLat, r.MaxLon, r.MaxLat));
        return new OfflineSchaetzung(kacheln, nFotos, karte + nFotos * FotoBytesSchaetzung + (Netz(r)?.Groesse ?? 0));
    }

    /// <summary>Das Straßennetz der Region, falls es eines gibt und dieses Gerät damit rechnen kann.</summary>
    public static RoutingPaket? Netz(KartenRegion r) => GeraeteRouting.Verfuegbar ? r.Routing : null;

    public static OfflineSchaetzung SchaetzeTour(List<(double lat, double lon)> route, double km, int stufe, List<FotoPunkt> fotos)
    {
        var (kacheln, bytes) = OfflineGebiet.Entlang(route, km, stufe).Schaetzung(MapQuellen.Offline.Schema);
        int nFotos = FotosNahRoute(route, fotos).Count;
        return new OfflineSchaetzung(kacheln, nFotos, bytes + (long)nFotos * FotoBytesSchaetzung);
    }

    /// <summary>Satz für Nutzer, die eine andere Kartenart sehen: Gespeichert wird immer „Wandern“.</summary>
    public static string KartenartHinweis =>
        Einst.Karte == Kartenmodus.Wandern ? "" : "\n\n" + L.T("offline_nur_wandern", L.T("km_wandern"));

    // ---- Downloads --------------------------------------------------------
    public static async Task<OfflineErgebnis> LadeRegionAsync(KartenRegion r, int stufe, HttpTileSource quelle,
        List<FotoPunkt> fotos, IProgress<(int done, int total, string phase)>? prog = null)
    {
        try
        {
            // Schon beim Start eintragen: Wird die App mittendrin beendet, bleibt der Download als angefangen
            // sichtbar und löschbar. Aus der Kachelzahl geht das nicht hervor, Nachbarregionen teilen sich Kacheln.
            var paket = new OfflinePaket(OfflinePaket.RegionPraefix + r.Id, r.Name, "region",
                0, 0, 0, Zeit(), OfflineGebiet.Von(r, stufe), Unvollstaendig: true, AusDateien: r.Karte != null);
            OfflinePakete.Hinzufuegen(paket);
            // Straßennetz zuerst: klein, und nach einem abgebrochenen Kartendownload schon benutzbar.
            bool routingFehler = false;
            if (Netz(r) is { } netz)
                try { await RoutingSpeicher.LadeAsync(r, netz, Phase(prog, "netz")); }
                catch (Exception ex) { routingFehler = true; Meldung.Notiz("ROUTING", "Download: " + ex.Message); }
            var (kacheln, grenze) = r.Karte != null
                ? (await KartenAblage.LadeAsync(r, stufe, Phase(prog, "mb")), false)
                : await OfflineKarte.DownloadAsync(quelle, OfflineGebiet.Von(r, stufe), Phase(prog, "kacheln"));
            var ids = fotos.Where(f => f.Id > 0 && InBbox(f, r.MinLon, r.MinLat, r.MaxLon, r.MaxLat)).Select(f => f.Id);
            var (nFotos, fbytes) = await OfflineFotos.LadeVieleAsync(ids, Phase(prog, "fotos"));
            long bytes = (r.Karte != null ? KartenAblage.Bytes(r.Id) : Kachelgroesse.Bytes(kacheln, stufe))
                + fbytes + (routingFehler ? 0 : Netz(r)?.Groesse ?? 0);
            bool fehlt = !RegionStand.Reicht(kacheln, SchaetzeRegion(r, stufe, new()).Kacheln, r.Karte != null);
            OfflinePakete.Hinzufuegen(paket with
            {
                Kacheln = kacheln, Fotos = nFotos, Bytes = bytes, Zeit = Zeit(), Unvollstaendig = routingFehler || fehlt,
            });
            return new OfflineErgebnis(true, kacheln, nFotos, bytes, RoutingFehler: routingFehler, Grenze: grenze,
                Unvollstaendig: fehlt);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return new OfflineErgebnis(false, 0, 0, 0, ex.Message); }
    }

    public static async Task<OfflineErgebnis> LadeTourAsync(string tourId, string name,
        List<(double lat, double lon)> route, double km, int stufe, HttpTileSource quelle, List<FotoPunkt> fotos,
        IProgress<(int done, int total, string phase)>? prog = null)
    {
        try
        {
            var gebiet = OfflineGebiet.Entlang(route, km, stufe);
            var (soll, sollBytes) = gebiet.Schaetzung(quelle.Schema);
            // Schon beim Start eintragen, wie bei der Region.
            var paket = new OfflinePaket("tour:" + tourId, name, "tour", 0, 0, 0, Zeit(), gebiet, Unvollstaendig: true);
            OfflinePakete.Hinzufuegen(paket);
            var (kacheln, grenze) = await OfflineKarte.DownloadAsync(quelle, gebiet, Phase(prog, "kacheln"));
            var ids = FotosNahRoute(route, fotos);
            var (nFotos, fbytes) = await OfflineFotos.LadeVieleAsync(ids, Phase(prog, "fotos"));
            long bytes = Anteil(sollBytes, kacheln, soll) + fbytes;
            OfflinePakete.Hinzufuegen(paket with
            {
                Kacheln = kacheln, Fotos = nFotos, Bytes = bytes, Zeit = Zeit(),
                Unvollstaendig = kacheln < soll * RegionStand.VollstaendigAb,
            });
            return new OfflineErgebnis(true, kacheln, nFotos, bytes, Grenze: grenze);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return new OfflineErgebnis(false, 0, 0, 0, ex.Message); }
    }

    /// <summary>Trägt einen Ausschnitt (Umgebung des Standorts) als Paket ein, damit er in „Meine Offline-Karten“
    /// steht und einzeln löschbar ist.</summary>
    public static void AusschnittEintragen(OfflineGebiet gebiet, int kacheln, ITileSchema schema)
    {
        var (soll, sollBytes) = gebiet.Schaetzung(schema);
        OfflinePakete.Hinzufuegen(new OfflinePaket($"ausschnitt:{Zeit()}",
            L.T("offline_ausschnitt", DateTime.Now.ToString("dd.MM.yyyy HH:mm")), "ausschnitt", kacheln, 0,
            Anteil(sollBytes, kacheln, soll), Zeit(), gebiet));
    }

    /// <summary>Größe der geladenen Kacheln, wenn nicht alle ankamen.</summary>
    private static long Anteil(long sollBytes, int kacheln, int soll) => soll == 0 ? 0 : sollBytes * kacheln / soll;

    public static OfflineGebiet Ausschnitt(MRect b, int minZoom, int maxZoom, int maxKacheln)
    {
        var (mnLon, mnLat) = SphericalMercator.ToLonLat(b.MinX, b.MinY);
        var (mxLon, mxLat) = SphericalMercator.ToLonLat(b.MaxX, b.MaxY);
        return new OfflineGebiet(mnLon, mnLat, mxLon, mxLat, minZoom, maxZoom, maxKacheln);
    }

    /// <summary>Rechteck, das Touren bis 31.12.2026 geladen haben. Nur noch zum Löschen alter Pakete.</summary>
    internal static OfflineGebiet AltesTourGebiet(List<(double lat, double lon)> route)
    {
        var (mnLon, mnLat, mxLon, mxLat) = TourBbox(route);
        return new OfflineGebiet(mnLon, mnLat, mxLon, mxLat, 11, 16, 4000);
    }

    // ---- Helfer -----------------------------------------------------------
    private static long Zeit() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static IProgress<(int, int)> Phase(IProgress<(int, int, string)>? prog, string phase) =>
        new Progress<(int done, int total)>(p => prog?.Report((p.done, p.total, phase)));

    private static bool InBbox(FotoPunkt f, double minLon, double minLat, double maxLon, double maxLat) =>
        f.Lat >= minLat && f.Lat <= maxLat && f.Lon >= minLon && f.Lon <= maxLon;

    internal static MRect MercatorBox(double minLon, double minLat, double maxLon, double maxLat)
    {
        var (x0, y0) = SphericalMercator.FromLonLat(minLon, minLat);
        var (x1, y1) = SphericalMercator.FromLonLat(maxLon, maxLat);
        return new MRect(x0, y0, x1, y1);
    }

    private static (double minLon, double minLat, double maxLon, double maxLat) TourBbox(
        List<(double lat, double lon)> route)
    {
        double mnLon = 180, mnLat = 90, mxLon = -180, mxLat = -90;
        foreach (var p in route)
        {
            if (p.lon < mnLon) mnLon = p.lon; if (p.lon > mxLon) mxLon = p.lon;
            if (p.lat < mnLat) mnLat = p.lat; if (p.lat > mxLat) mxLat = p.lat;
        }
        return (mnLon - TourPuffer, mnLat - TourPuffer, mxLon + TourPuffer, mxLat + TourPuffer);
    }

    // Foto-Ids, die ≤150 m an der Route liegen (mit grober bbox-Vorfilterung).
    private static List<int> FotosNahRoute(List<(double lat, double lon)> route, List<FotoPunkt> fotos)
    {
        var ids = new List<int>();
        if (route.Count < 2) return ids;
        var (mnLon, mnLat, mxLon, mxLat) = TourBbox(route);
        foreach (var f in fotos)
        {
            if (f.Id <= 0) continue;
            if (f.Lat < mnLat || f.Lat > mxLat || f.Lon < mnLon || f.Lon > mxLon) continue;
            double best = double.MaxValue;
            for (int i = 1; i < route.Count; i++)
            {
                double d = NavGeo.DistanzZuSegment(f.Lat, f.Lon, route[i - 1], route[i]);
                if (d < best) best = d;
                if (best <= 40) break;
            }
            if (best <= FotoNahMeter) ids.Add(f.Id);
        }
        return ids.Distinct().ToList();
    }
}
