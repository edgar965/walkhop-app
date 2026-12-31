using NUnit.Framework;

namespace WalkHop.UITests;

/// <summary>Kopfleiste: bleibt nach jedem Seitenwechsel unter der Statusleiste und bedienbar.</summary>
[TestFixture]
public class KopfleisteTests : AppBasis
{
    [OneTimeSetUp]
    public void Init() => Neustart();

    // Beim zweiten Öffnen einer Seite lag die Leiste unter der Uhrzeit, der Menüknopf nahm keinen Tipp an (30.12.2026).
    [Test]
    public void Seite_zweimal_oeffnen_Leiste_bleibt_an_ihrer_Stelle()
    {
        GehZu("Einstellungen");
        int erst = Driver.FindElement(ResId("kopf_menue")).Location.Y;
        GehZu("Karte");
        GehZu("Einstellungen");
        Assert.That(Driver.FindElement(ResId("kopf_menue")).Location.Y, Is.EqualTo(erst));
        GehZu("Karte");   // gelingt nur, wenn der Menüknopf noch reagiert
    }

    [Test]
    public void Zurueck_Taste_schliesst_zuerst_das_Menue()
    {
        OeffneFlyout();
        Driver.Navigate().Back();
        Assert.That(Da(ResId("kopf_menue")), "App ist nicht mehr vorn");
        Assert.That(Fehlt(Text("App beenden")), "Menü ist noch offen");
    }
}
