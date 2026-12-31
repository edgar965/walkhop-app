namespace WalkHop;

/// <summary>Trägt in der Liste den größten Ort am Start einer Route nach. Sucht nur in den Ortslisten der geladenen
/// Regionen: Der Server würde dafür wissen müssen, wo die Wanderung begann, und „nur auf dem Handy" stimmte nicht mehr.
/// Ohne geladene Region bleibt es beim Datum.</summary>
internal static class RoutenOrte
{
    private const int HoechstensJeLauf = 40;   // jede Suche liest die Ortslisten ganz

    /// <summary>True, wenn ein Ort dazugekommen ist. Nicht auf dem UI-Thread aufrufen.</summary>
    internal static bool Nachtragen(IEnumerable<(DateOnly Tag, RoutenEintrag Eintrag)> routen)
    {
        try
        {
            var listen = (GeocodeService.OrtslistenPfade?.Invoke() ?? new()).Where(File.Exists).Select(File.ReadAllText).ToList();
            if (listen.Count == 0) return false;
            bool neu = false;
            foreach (var (tag, _) in routen.Where(r => r.Eintrag.Ort == null).Take(HoechstensJeLauf))
            {
                if (Tagesweg.Ordner.Lesen(tag) is not [var start, ..]) continue;
                if (OfflineOrte.Groesster(listen, start.Lat, start.Lon, GruppenOrt.UmkreisKm) is not { } ort) continue;
                Tagesweg.Ordner.Aendern(tag, e => e with { Ort = ort });
                neu = true;
            }
            return neu;
        }
        catch (Exception ex) { Meldung.Nebenbei("Orte der Routen", ex); return false; }
    }
}
