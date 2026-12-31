namespace WalkHop;

/// <summary>Lädt, zählt und löscht die fertigen Kartendateien einer Region:
/// <c>kartencache/karten/&lt;Region&gt;/&lt;Stand&gt;_&lt;Stufe&gt;.mbtiles</c>. Gezeigt werden sie über <see cref="KartenArchiv"/>.</summary>
public static class KartenAblage
{
    private const double MB = 1024 * 1024;

    // Timeout gilt nur bis zur ersten Antwort, danach zählt die Stille auf der Leitung.
    private static readonly DateiLader _lader = new(new HttpClient { Timeout = TimeSpan.FromSeconds(60) },
        stille: TimeSpan.FromSeconds(30), pause: TimeSpan.FromSeconds(2));

    /// <summary>Kacheln der Region bis zu dieser Stufe, die schon da sind; Angefangenes zählt anteilig.</summary>
    public static int Geladen(KartenRegion r, int stufe) => r.Karte!.Bis(stufe).Sum(t =>
    {
        var pfad = Pfad(r, t);
        if (File.Exists(pfad)) return t.Kacheln;
        var teil = new FileInfo(pfad + DateiLader.TeilEndung);
        // Nie die volle Zahl: Vollständig ist eine Datei erst nach der Prüfsumme.
        return teil.Exists ? (int)Math.Min(t.Kacheln - 1, t.Kacheln * teil.Length / t.Groesse) : 0;
    });

    public static long Bytes(string region) => !Directory.Exists(Ordner(region)) ? 0
        : new DirectoryInfo(Ordner(region)).EnumerateFiles().Sum(f => f.Length);

    /// <summary>Lädt, was bis zu dieser Stufe fehlt. Bricht es ab, bleibt das Geladene da und der nächste Aufruf macht
    /// dort weiter.</summary>
    /// <param name="prog">In Megabyte.</param>
    /// <returns>Kacheln wie <see cref="Geladen"/>.</returns>
    public static async Task<int> LadeAsync(KartenRegion r, int stufe, IProgress<(int done, int total)>? prog = null)
    {
        var teile = r.Karte!.Bis(stufe);
        Directory.CreateDirectory(Ordner(r.Id));
#if IOS
        // Bis zu 2 GB, jederzeit neu ladbar: gehört nicht in die iCloud-Sicherung des Nutzers.
        Foundation.NSFileManager.SetSkipBackupAttribute(KartenArchiv.Ordner, true);
#endif
        int gesamt = (int)Math.Round(teile.Sum(t => t.Groesse) / MB), gemeldet = -1;
        long davor = 0;
        void Melden(long bytes)
        {
            int mb = (int)Math.Round((davor + bytes) / MB);
            if (mb != gemeldet) prog?.Report((gemeldet = mb, gesamt));
        }
        try
        {
            foreach (var t in teile)
            {
                var pfad = Pfad(r, t);
                if (!File.Exists(pfad))
                {
                    await _lader.HolenAsync(t.Url, pfad, t.Groesse, t.Sha256, Melden);
                    KartenArchiv.Aendern(() => { });   // gleich mit anzeigen
                }
                davor += t.Groesse;
                Melden(0);
            }
            // Erst jetzt weg mit der alten Ausgabe und mit Resten feinerer Stufen aus einem abgebrochenen Download.
            var behalten = teile.Select(t => Pfad(r, t)).ToHashSet();
            KartenArchiv.Aendern(() =>
            {
                foreach (var alt in Directory.GetFiles(Ordner(r.Id)).Where(f => !behalten.Contains(f))) File.Delete(alt);
            });
        }
        catch (Exception ex) { Meldung.Notiz("KARTENDATEI", $"{r.Id} bis Stufe {stufe} abgebrochen: {ex.Message}"); }
        return Geladen(r, stufe);
    }

    public static void Loeschen(string region)
    {
        if (Directory.Exists(Ordner(region)))
            KartenArchiv.Aendern(() => Directory.Delete(Ordner(region), true));
    }

    private static string Ordner(string region) => Path.Combine(KartenArchiv.Ordner, region);

    private static string Pfad(KartenRegion r, KartenTeil t) => Path.Combine(Ordner(r.Id), $"{r.Karte!.Stand}_{t.Bis}.mbtiles");
}
