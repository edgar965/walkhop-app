using Xunit;

namespace WalkHop.Tests;

/// <summary>Auswahlfenster liefern nur den Text zurück: Jeder Eintrag braucht seinen eigenen.</summary>
public class AuswahllisteTests
{
    [Fact]
    public void Verschiedene_Namen_bleiben_wie_sie_sind()
        => Assert.Equal(new[] { "Am Kirchberg", "Bäckerei" },
            Auswahlliste.Eindeutig(new[] { ("Am Kirchberg", 100.0), ("Bäckerei", 200.0) }, false));

    [Fact]
    public void Gleiche_Namen_bekommen_ihre_Entfernung()
        => Assert.Equal(new[] { "Am Wiesenrand · 120 m", "Am Kirchberg", "Am Wiesenrand · 850 m" },
            Auswahlliste.Eindeutig(new[] { ("Am Wiesenrand", 124.0), ("Am Kirchberg", 5.0), ("Am Wiesenrand", 847.0) }, false));

    [Fact]
    public void Gleicher_Name_und_gleiche_Entfernung_wird_nummeriert()
        => Assert.Equal(new[] { "Ziel · 120 m", "Ziel · 120 m (2)", "Ziel · 120 m (3)" },
            Auswahlliste.Eindeutig(new[] { ("Ziel", 121.0), ("Ziel", 122.0), ("Ziel", 123.0) }, false));

    [Fact]
    public void Leere_Liste_bleibt_leer()
        => Assert.Empty(Auswahlliste.Eindeutig(Array.Empty<(string, double)>(), false));
}
