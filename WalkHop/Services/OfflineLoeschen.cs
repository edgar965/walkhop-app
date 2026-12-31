using BruTile;
using BruTile.Cache;

namespace WalkHop;

/// <summary>Löscht eine einzelne Offline-Karte vom Gerät: Kartendateien, Kacheln aller Kartenarten, Fotos und Straßennetz.
/// Der Kachelspeicher ist geteilt, darum bleibt alles liegen, was eine andere gespeicherte Karte braucht.</summary>
public static class OfflineLoeschen
{
    /// <summary>Löscht die Karte <paramref name="id"/>. false = ihr Umfang ist unbekannt (ältere Pakete ohne
    /// gespeichertes Gebiet, gerade kein Internet); dann wurde nichts gelöscht.</summary>
    /// <param name="region">Gesetzt beim Löschen aus der Regionenliste, auch für abgebrochene Downloads ohne Paket.</param>
    public static async Task<bool> LoeschenAsync(string id, KartenRegion? region = null)
    {
        var pakete = OfflinePakete.Laden();
        var paket = pakete.FirstOrDefault(p => p.Id == id);
        var andere = pakete.Where(p => p.Id != id).ToList();

        // Pakete aus älteren App-Versionen kennen ihr Gebiet nicht: beim Server nachschlagen.
        var ohneGebiet = andere.Append(paket).Where(p => p != null && p.Gebiet == null).Select(p => p!).ToList();
        if (region != null) ohneGebiet.RemoveAll(p => p.Id == id);
        var nachgeschlagen = await NachschlagenAsync(ohneGebiet);
        if (nachgeschlagen == null) return false;
        OfflineGebiet? GebietVon(OfflinePaket p) => p.Gebiet ?? nachgeschlagen.GetValueOrDefault(p.Id);

        var ziel = region != null ? OfflineGebiet.Von(region, region.Stufen.Max()) : paket != null ? GebietVon(paket) : null;
        // Fertige Dateien: Einzelne Kacheln gibt es höchstens von früher oder vom Ansehen, bei Regionen nie feiner als 15.
        // Gemessen: Bei Berlin bis Stufe 17 danach zu suchen dauerte unter Windows rund 5 s (31.12.2026).
        if (ziel != null && (region?.Karte != null || paket is { AusDateien: true }))
            ziel = ziel with { MaxZoom = KartenRegion.FeineStufe };
        // Kacheln der Stufe 15 können auch da sein, wenn zuletzt nur Stufe 14 gewählt wurde. Ganze Länder gibt es nur gröber.
        else if (ziel is { MaxZoom: >= KartenRegion.StandardMaxZoom } && id.StartsWith(OfflinePaket.RegionPraefix, StringComparison.Ordinal))
            ziel = ziel with { MaxZoom = Math.Max(ziel.MaxZoom, KartenRegion.FeineStufe) };
        // Ebenso bei Touren: erst Stufe 16 geladen, dann noch einmal mit 15.
        else if (ziel != null && paket is { IstTour: true }) ziel = ziel with { MaxZoom = Math.Max(ziel.MaxZoom, StufenWahl.Fein) };
        var bleibt = andere.Select(GebietVon).OfType<OfflineGebiet>().ToList();
        // Karten in eigenen Dateien brauchen den geteilten Kachelspeicher nicht, nur ihre Fotos.
        var bleibtKacheln = andere.Where(p => !p.AusDateien).Select(GebietVon).OfType<OfflineGebiet>().ToList();

        int kacheln = 0, fotos = 0;
        if (ziel != null)
        {
            var fotoPunkte = await FotosAsync();
            await Task.Run(() =>
            {
                kacheln = KachelnLoeschen(ziel, bleibtKacheln);
                foreach (var f in fotoPunkte.Where(f => f.Id > 0 && ziel.Enthaelt(f.Lat, f.Lon)
                                                        && !bleibt.Any(g => g.Enthaelt(f.Lat, f.Lon))))
                    if (OfflineFotos.Loeschen(f.Id)) fotos++;
            });
        }
        if (id.StartsWith(OfflinePaket.RegionPraefix, StringComparison.Ordinal))
        {
            var regionId = id[OfflinePaket.RegionPraefix.Length..];
            await RoutingSpeicher.LoeschenAsync(regionId);
            await Task.Run(() => KartenAblage.Loeschen(regionId));
        }
        OfflinePakete.Entfernen(id);
        Meldung.Notiz("REGION", $"{id} gelöscht: {kacheln} Kacheln, {fotos} Fotos");
        return true;
    }

    private static int KachelnLoeschen(OfflineGebiet ziel, List<OfflineGebiet> bleibt)
    {
        int n = 0;
        foreach (var modus in Enum.GetValues<Kartenmodus>())
        {
            var quelle = MapQuellen.Quelle(modus);
            if (quelle.PersistentCache is not FileCache cache) continue;
            // Nur Gebiete, die das Ziel berühren; ihre Kacheln als Menge, damit Randkacheln stehen bleiben.
            var behalten = new HashSet<TileIndex>();
            foreach (var g in bleibt.Where(ziel.Beruehrt))
                foreach (var info in g.Kacheln(quelle.Schema)) behalten.Add(info.Index);
            foreach (var info in ziel.Kacheln(quelle.Schema))
            {
                if (behalten.Contains(info.Index)) continue;
                var datei = cache.GetFileName(info.Index);
                if (!File.Exists(datei)) continue;
                File.Delete(datei);
                n++;
            }
        }
        return n;
    }

    // null = Server nicht erreichbar. Fehlt nur ein einzelnes Paket (Tour gelöscht), steht es nicht im Ergebnis.
    private static async Task<Dictionary<string, OfflineGebiet>?> NachschlagenAsync(List<OfflinePaket> pakete)
    {
        var aus = new Dictionary<string, OfflineGebiet>();
        if (pakete.Any(p => !p.IstTour))
        {
            var regionen = await RegionenService.LadeAsync();
            if (regionen.Count == 0) return null;
            foreach (var r in regionen) aus[OfflinePaket.RegionPraefix + r.Id] = OfflineGebiet.Von(r, r.MaxZoom);
        }
        if (pakete.Any(p => p.IstTour))
        {
            try
            {
                foreach (var t in await TourService.LadeTourenAsync())
                    if (t.Route.Count > 1) aus["tour:" + t.Id] = OfflineManager.AltesTourGebiet(t.Route);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return null; }
        }
        return aus;
    }

    // Ohne Internet bleiben die (kleinen) Fotos liegen; „Offline-Cache leeren“ nimmt sie mit.
    private static async Task<List<FotoPunkt>> FotosAsync()
    {
        if (!Directory.Exists(OfflineFotos.Verzeichnis)) return new();
        try { return await FotoService.LadeAsync(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return new(); }
    }
}
