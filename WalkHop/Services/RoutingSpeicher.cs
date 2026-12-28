using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace WalkHop;

/// <summary>Ablage der Offline-Pakete (Straßennetz + Ortsliste) je Region: laden, prüfen, entpacken, auflisten.
/// Liegt im Karten-Cache; „Offline-Daten löschen" entfernt sie damit mit.</summary>
public static class RoutingSpeicher
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };

    private static string Ordner => Path.Combine(OfflineKarte.CacheDir, "routing");

    /// <summary>Hängt die Ablage in Routenrechner und Ortssuche ein (App-Start).</summary>
    public static void Registrieren()
    {
        GeraeteRouting.Gebiete = Gebiete;
        GeocodeService.OrtslistenPfade = () => Gebiete().Select(g => OrtePfad(g.Id)).ToList();
    }

    /// <summary>Alle vollständig geladenen Netze. Die .json entsteht erst, wenn Netz und Orte fertig sind.</summary>
    public static IReadOnlyList<RoutingGebiet> Gebiete()
    {
        var liste = new List<RoutingGebiet>();
        if (!Directory.Exists(Ordner)) return liste;
        foreach (var datei in Directory.EnumerateFiles(Ordner, "*.gebiet.json"))
        {
            try
            {
                var g = JsonSerializer.Deserialize<Eintrag>(File.ReadAllText(datei));
                if (g != null && File.Exists(Path.Combine(Ordner, g.Netz)))
                    // Pfad jedes Mal neu bilden: iOS verschiebt den App-Ordner bei Updates.
                    liste.Add(new RoutingGebiet(g.Id, Path.Combine(Ordner, g.Netz), g.MinLon, g.MinLat, g.MaxLon, g.MaxLat));
            }
            catch (Exception ex) { Meldung.Notiz("ROUTING", $"{Path.GetFileName(datei)} unlesbar: {ex.Message}"); }
        }
        return liste;
    }

    /// <summary>Liegen Netz und Ortsliste der Region in genau dieser Ausgabe vor?</summary>
    public static bool Aktuell(KartenRegion r, RoutingPaket paket) => File.Exists(OrtePfad(r.Id))
        && Gebiete().Any(g => g.TarPfad == Path.Combine(Ordner, $"{r.Id}-{paket.Stand}.tar"));

    /// <summary>Lädt Netz und Ortsliste der Region. Wirft bei Netzfehler oder falscher Prüfsumme; ein schon
    /// vorhandenes älteres Paket bleibt dann benutzbar.</summary>
    public static async Task LadeAsync(KartenRegion r, RoutingPaket paket, IProgress<(int done, int total)>? prog = null)
    {
        Directory.CreateDirectory(Ordner);
        string netz = $"{r.Id}-{paket.Stand}.tar";
        string netzPfad = Path.Combine(Ordner, netz);
        string verzeichnis = Path.Combine(Ordner, r.Id + ".gebiet.json");
        if (Aktuell(r, paket)) return;

        await HoleAsync(paket.Orte, OrtePfad(r.Id), null);
        await HoleAsync(paket.Netz, netzPfad, prog);
        File.WriteAllText(verzeichnis, JsonSerializer.Serialize(
            new Eintrag(r.Id, netz, r.MinLon, r.MinLat, r.MaxLon, r.MaxLat)));

        await GeraeteRouting.SchliessenAsync();
        foreach (var alt in Directory.EnumerateFiles(Ordner, r.Id + "-*.tar"))
            if (alt != netzPfad) File.Delete(alt);
    }

    /// <summary>Entfernt Straßennetz und Ortsliste einer Region vom Gerät.</summary>
    public static async Task LoeschenAsync(string id)
    {
        if (!Directory.Exists(Ordner)) return;
        File.Delete(Path.Combine(Ordner, id + ".gebiet.json"));   // zuerst: ab jetzt rechnet niemand mehr damit
        await GeraeteRouting.SchliessenAsync();
        File.Delete(OrtePfad(id));
        foreach (var netz in Directory.EnumerateFiles(Ordner, id + "-*.tar").ToList()) File.Delete(netz);
    }

    private static string OrtePfad(string id) => Path.Combine(Ordner, id + ".orte.json");

    private static async Task HoleAsync(RoutingDatei datei, string ziel, IProgress<(int done, int total)>? prog)
    {
        string gepackt = ziel + ".gz.teil", entpackt = ziel + ".teil";
        try
        {
            using (var resp = await _http.GetAsync(AppConfig.ApiBase + datei.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using var ein = await resp.Content.ReadAsStreamAsync();
                await using var aus = File.Create(gepackt);
                await KopiereAsync(ein, aus, datei.Groesse, prog);
            }
            await using (var ein = File.OpenRead(gepackt))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(ein)).Equals(datei.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Prüfsumme stimmt nicht: " + datei.Url);
            await using (var gz = new GZipStream(File.OpenRead(gepackt), CompressionMode.Decompress))
            await using (var aus = File.Create(entpackt))
                await gz.CopyToAsync(aus);
            File.Move(entpackt, ziel, overwrite: true);
        }
        finally
        {
            File.Delete(gepackt);
            File.Delete(entpackt);
        }
    }

    // Fortschritt in 100-KB-Schritten.
    private static async Task KopiereAsync(Stream ein, Stream aus, long gesamt, IProgress<(int done, int total)>? prog)
    {
        var puffer = new byte[100 * 1024];
        long fertig = 0;
        int n;
        while ((n = await ein.ReadAsync(puffer)) > 0)
        {
            await aus.WriteAsync(puffer.AsMemory(0, n));
            fertig += n;
            prog?.Report(((int)(fertig / puffer.Length), (int)(gesamt / puffer.Length) + 1));
        }
    }

    private record Eintrag(string Id, string Netz, double MinLon, double MinLat, double MaxLon, double MaxLat);
}
