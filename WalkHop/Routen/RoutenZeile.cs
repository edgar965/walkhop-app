namespace WalkHop;

/// <summary>Ein Eintrag der Liste „Meine Routen": die Route auf dem Gerät, ihr Gegenstück im Konto oder beides.
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public sealed record RoutenZeile(DateOnly Tag, RoutenEintrag? Lokal, ServerRoute? Server)
{
    /// <summary>Selbst vergebener Name, sonst leer.</summary>
    public string Name => (Lokal != null ? Lokal.Name : Server?.Name) ?? "";

    public string Ort => (Lokal != null ? Lokal.Ort : Server?.Ort) ?? "";
    public double Meter => Lokal?.Meter ?? Server?.Meter ?? 0;
    public int GehzeitS => Lokal?.GehzeitS ?? Server?.GehzeitS ?? 0;
    public bool NurImKonto => Lokal == null;
    public bool ImKonto => Server != null || Lokal?.AufServer == true;

    /// <summary>Eindeutig auch bei mehreren alten Aufnahmen am selben Tag.</summary>
    public string Schluessel => Lokal == null && Server is { Tag: null } alt ? "alt_" + alt.Id : RoutenOrdner.TagText(Tag);

    /// <summary>Neueste zuerst. Liegt ein Tag hier und im Konto, gibt es ihn einmal, mit den Werten vom Gerät. Tage mit
    /// einem einzigen Punkt fehlen: Da gibt es nichts zu zeigen.</summary>
    public static List<RoutenZeile> Zusammen(IEnumerable<(DateOnly Tag, RoutenEintrag Eintrag)> lokal, IReadOnlyList<ServerRoute>? server)
    {
        var imKonto = (server ?? []).Where(r => r.Tag != null).ToDictionary(r => r.Tag!.Value);
        var zeilen = lokal.Where(r => r.Eintrag.Meter > 0)
            .Select(r => new RoutenZeile(r.Tag, r.Eintrag, imKonto.GetValueOrDefault(r.Tag))).ToList();
        var hier = zeilen.Select(z => z.Tag).ToHashSet();
        foreach (var r in server ?? [])
            if (r.Tag is not { } tag) zeilen.Add(new RoutenZeile(DateOnly.FromDateTime(r.Zeitpunkt.LocalDateTime), null, r));
            else if (!hier.Contains(tag)) zeilen.Add(new RoutenZeile(tag, null, r));
        return zeilen.OrderByDescending(z => z.Tag).ThenByDescending(z => z.Server?.Zeitpunkt).ToList();
    }
}
