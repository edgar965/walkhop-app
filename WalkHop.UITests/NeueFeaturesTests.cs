using NUnit.Framework;

namespace WalkHop.UITests;

/// <summary>Neue Navigations-Funktionen: Sprachansage-Toggle (Voice-Pfad).
/// EIN Neustart je Fixture im OneTimeSetUp, dann nur Prüfungen.
/// (Der frühere 👥-Gruppen-Knopf ist aus der Navi-Leiste entfernt – Gruppe sitzt jetzt in
/// Einstellungen → Tab „Gruppe"; abgedeckt von GruppeTests.)</summary>
[TestFixture]
public class NaviNeuTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); GehZu("Navigation"); }

    // Sprachansage: der Ton-Knopf löst die TTS-Ausgabe aus (Sprich(...)). Hier als Rauch-Test –
    // Audio lässt sich nicht prüfen, aber das Ein-/Ausschalten darf die App nicht abstürzen lassen.
    [Test]
    public void Ton_Knopf_reagiert_ohne_Absturz()
    {
        Assert.That(Da(ResId("navi_ton")), Is.True, "Ton-Knopf 'navi_ton' fehlt");
        Tap(ResId("navi_ton"));    // schaltet Ansagen EIN → Sprich(...) → TTS
        Warte(900);
        Tap(ResId("navi_ton"));    // wieder AUS
        Warte(500);
        Assert.That(Da(ResId("navi_ton")), Is.True, "Leiste nach Ton-Toggle weg → Absturz?");
    }
}

/// <summary>Offline-Karten: Knopf „Region laden“ (seit 27.12.2026, vorher „Region offline speichern“) + Pakete-Liste im Tab „Karte".</summary>
[TestFixture]
public class EinstOfflineRegionTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Karte"); }

    [TestCase("Region laden")]
    [TestCase("Meine Offline-Karten")]
    public void Karte_zeigt_Offline_Region(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Karte");
}
