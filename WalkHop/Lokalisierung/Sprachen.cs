namespace WalkHop;

/// <summary>Alle Sprachen der App, in der Reihenfolge der Auswahl (nach Eigenname). Eine neue Sprache braucht: eine
/// Texttabelle in <c>Lokalisierung/Sprachen/</c>, eine Zeile hier, ihre Locale in <c>djangoCode/core/navi.py</c>
/// (SPRACHEN) und für das iPhone <c>Platforms/iOS/Resources/&lt;kürzel&gt;.lproj</c> samt Eintrag in Info.plist.</summary>
public static class Sprachen
{
    private static readonly AppSprache _englisch = new("en", "eng", "en-US", "English", () => Texte.En);

    public static IReadOnlyList<AppSprache> Alle { get; } = new[]
    {
        new AppSprache("cs", "ces", "cs-CZ", "Čeština", TexteCs.Erzeuge),
        new AppSprache("de", "deu", "de-DE", "Deutsch", () => Texte.De),
        _englisch,
        new AppSprache("es", "spa", "es-ES", "Español", TexteEs.Erzeuge),
        new AppSprache("fr", "fra", "fr-FR", "Français", TexteFr.Erzeuge),
        new AppSprache("it", "ita", "it-IT", "Italiano", TexteIt.Erzeuge),
        new AppSprache("hu", "hun", "hu-HU", "Magyar", TexteHu.Erzeuge),
        new AppSprache("nl", "nld", "nl-NL", "Nederlands", TexteNl.Erzeuge),
        new AppSprache("pl", "pol", "pl-PL", "Polski", TextePl.Erzeuge),
        new AppSprache("pt", "por", "pt-PT", "Português", TextePt.Erzeuge),
        new AppSprache("ro", "ron", "ro-RO", "Română", TexteRo.Erzeuge),
        new AppSprache("sv", "swe", "sv-SE", "Svenska", TexteSv.Erzeuge),
        new AppSprache("tr", "tur", "tr-TR", "Türkçe", TexteTr.Erzeuge),
        new AppSprache("el", "ell", "el-GR", "Ελληνικά", TexteEl.Erzeuge),
        new AppSprache("bg", "bul", "bg-BG", "Български", TexteBg.Erzeuge),
        new AppSprache("ru", "rus", "ru-RU", "Русский", TexteRu.Erzeuge),
        new AppSprache("uk", "ukr", "uk-UA", "Українська", TexteUk.Erzeuge),
    };

    /// <summary>Sprache zum Kürzel; Englisch, wenn es sie nicht gibt.</summary>
    public static AppSprache Finde(string? kuerzel) => Alle.FirstOrDefault(s => s.Kuerzel == kuerzel) ?? _englisch;
}
