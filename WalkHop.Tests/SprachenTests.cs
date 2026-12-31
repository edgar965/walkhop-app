using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Alle Sprachen der App: vollständig, mit denselben Platzhaltern wie Deutsch, richtig aufgelöst.</summary>
public partial class SprachenTests
{
    // Reine Zahlen- und Symbolmuster; sie gelten in jeder Sprache und kommen über den Rückfall aus Texte.En.
    private static readonly string[] _ohneSprache =
    {
        "dlg_badges", "dlg_badges_grad", "dlg_dauer_h", "fac_wandern_mittel", "region_zeile", "standardpunkt_label", "ue_ort_gefunden",
    };

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex Platzhalter();

    public static TheoryData<string> Kuerzel()
    {
        var daten = new TheoryData<string>();
        foreach (var s in Sprachen.Alle) daten.Add(s.Kuerzel);
        return daten;
    }

    [Theory, MemberData(nameof(Kuerzel))]
    public void Jede_Sprache_hat_alle_Texte(string kuerzel)
    {
        var tabelle = Sprachen.Finde(kuerzel).Tabelle;
        Assert.Empty(Texte.De.Keys.Except(tabelle.Keys).Except(_ohneSprache));
        Assert.Empty(tabelle.Keys.Except(Texte.De.Keys));
        Assert.DoesNotContain(tabelle, t => string.IsNullOrWhiteSpace(t.Value));
    }

    [Theory, MemberData(nameof(Kuerzel))]
    public void Platzhalter_stimmen_mit_Deutsch_ueberein(string kuerzel)
    {
        static string Liste(string text) => string.Join(" ", Platzhalter().Matches(text).Select(m => m.Value).Order());
        var falsch = Sprachen.Finde(kuerzel).Tabelle.Where(t => Liste(t.Value) != Liste(Texte.De[t.Key])).Select(t => t.Key);
        Assert.Empty(falsch);
    }

    [Theory, MemberData(nameof(Kuerzel))]
    public void Tagesformat_ist_gueltig(string kuerzel)
    {
        var sprache = Sprachen.Finde(kuerzel);
        var tag = new DateTime(2026, 12, 31).ToString(Texte.Hole("routen_tag_format", kuerzel), new CultureInfo(sprache.Locale));
        Assert.Contains("31", tag);
    }

    [Fact]
    public void Unbekannte_Sprache_wird_Englisch()
    {
        Assert.Equal("en", Sprachen.Finde("xx").Kuerzel);
        Assert.Equal("en", Sprachen.Finde(null).Kuerzel);
        Assert.Equal(Texte.En["region_zeile"], Texte.Hole("region_zeile", "fr"));
        Assert.Equal("gibt_es_nicht", Texte.Hole("gibt_es_nicht", "fr"));
    }

    [Theory]
    [InlineData("es", "es-MX", true)]
    [InlineData("es", "spa", true)]
    [InlineData("es", "est", false)]
    [InlineData("pl", "pol", true)]
    [InlineData("de", "de_AT", true)]
    [InlineData("nl", "", false)]
    [InlineData("nl", null, false)]
    public void Stimme_passt_zur_Sprache(string kuerzel, string? stimme, bool passt)
        => Assert.Equal(passt, Sprachen.Finde(kuerzel).PasstZu(stimme));
}
