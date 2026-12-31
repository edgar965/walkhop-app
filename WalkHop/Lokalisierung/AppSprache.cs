namespace WalkHop;

/// <summary>Eine Sprache der App: Kürzel, Format- und Navi-Locale, Name in der Sprache selbst und ihre Texte.
/// Die Tabelle entsteht erst beim ersten Zugriff; geladen ist damit nur, was der Nutzer gewählt hat.</summary>
public sealed class AppSprache
{
    private readonly Lazy<IReadOnlyDictionary<string, string>> _tabelle;

    public AppSprache(string kuerzel, string kuerzel3, string locale, string name, Func<Dictionary<string, string>> tabelle)
    {
        Kuerzel = kuerzel;
        Kuerzel3 = kuerzel3;
        Locale = locale;
        Name = name;
        _tabelle = new Lazy<IReadOnlyDictionary<string, string>>(tabelle);
    }

    /// <summary>Zwei Buchstaben, z. B. „fr"; so steht die Wahl in <see cref="Einst"/>.</summary>
    public string Kuerzel { get; }

    /// <summary>Drei Buchstaben, z. B. „fra"; manche Android-Geräte benennen ihre Stimmen so.</summary>
    public string Kuerzel3 { get; }

    /// <summary>BCP-47-Code für Zahlen, Datum, Valhalla und Sprachausgabe, z. B. „fr-FR".</summary>
    public string Locale { get; }

    /// <summary>Name in der Sprache selbst, damit ihn jeder in der Auswahl wiederfindet.</summary>
    public string Name { get; }

    public IReadOnlyDictionary<string, string> Tabelle => _tabelle.Value;

    /// <summary>Gehört eine Stimme („es", „spa", „es-MX", „es_ES") zu dieser Sprache? Das Land ist egal. Nur der ganze
    /// erste Teil zählt: „est" ist Estnisch, nicht Spanisch.</summary>
    public bool PasstZu(string? stimme)
    {
        var teil = (stimme ?? "").Split('-', '_')[0];
        return teil.Equals(Kuerzel, StringComparison.OrdinalIgnoreCase) || teil.Equals(Kuerzel3, StringComparison.OrdinalIgnoreCase);
    }
}
