using NUnit.Framework;

namespace WalkHop.UITests;

/// <summary>Tab „Allgemein". EIN Neustart + Navigation im OneTimeSetUp, dann nur Prüfungen.</summary>
[TestFixture]
public class EinstAllgemeinTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Allgemein"); }

    [TestCase("App-Sprache")]
    [TestCase("Einstellung der Einheiten")]
    [TestCase("Bildschirm anlassen")]
    [TestCase("Kompakter Suchmodus")]
    [TestCase("Nur über WLAN hochladen")]
    // Protokoll und Server-Adresse stecken zugeklappt darunter (ProtokollFunktionTests klappt auf)
    [TestCase("Für Entwickler")]
    [TestCase("Verwendete Software")]
    public void Allgemein_zeigt(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Allgemein");
}

/// <summary>Tab „Navigation" – inkl. der aus dem Karten-Sheet verschobenen Steuerungen.</summary>
[TestFixture]
public class EinstNavigationTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Navigation"); }

    [TestCase("FORTBEWEGUNG")]
    [TestCase("Fuß")]
    [TestCase("Rad")]
    [TestCase("WEGTYP")]
    [TestCase("Befestigt")]
    [TestCase("Neutral")]
    [TestCase("Offroad")]
    [TestCase("ROUTENOPTIONEN")]
    [TestCase("Autobahn vermeiden")]
    [TestCase("Unbefestigte Wege vermeiden")]
    [TestCase("Schlechte Oberflächen vermeiden")]
    // Offroad: Umwege in Kauf nehmen (%) – neuer Abschnitt
    [TestCase("OFFROAD")]
    [TestCase("Umwege in Kauf nehmen")]
    [TestCase("FARBMODUS")]
    [TestCase("Auto-Modus")]
    [TestCase("Tagmodus")]
    [TestCase("Nachtmodus")]
    // Gewanderte Route (Anzeige + Farbe) – neuer Abschnitt
    [TestCase("GEWANDERTE ROUTE")]
    [TestCase("Gewanderte Route auf der Karte anzeigen")]
    [TestCase("Sprachnavigation")]
    [TestCase("Lautstärke der Anweisungen")]
    [TestCase("Abbiege-Töne")]   // umbenannt von „Benachrichtigungstöne"
    [TestCase("Sprache der Navigation")]
    // „Bluetooth-Wiedergabe" + „KARTENANSICHT/Geneigte Ansicht/2D-Ansicht" wurden entfernt
    // (nicht unterstützt: 3D in Mapsui nicht möglich, BT-Audio-Routing nicht umgesetzt).
    public void Navigation_zeigt(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Navigation");
}

/// <summary>Tab „Karte" – inkl. Kartenmodus/Overlay (aus dem Karten-Sheet verschoben).</summary>
[TestFixture]
public class EinstKarteTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Karte"); }

    [TestCase("KARTENMODUS")]
    [TestCase("Wandern")]
    [TestCase("Standard")]
    [TestCase("Satellit")]
    [TestCase("Markierte Wege zeigen")]
    // „Schattiertes Relief" + „Hangneigung" entfernt (keine zuverlässige freie Tile-Quelle).
    [TestCase("Manuelle Kartendrehung")]
    [TestCase("OFFLINE-KARTEN")]
    [TestCase("Belegter Platz")]
    [TestCase("Alle Offline-Karten löschen")]
    public void Karte_zeigt(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Karte");
}

/// <summary>Tab „Routen": die gelaufenen Wege.</summary>
[TestFixture]
public class EinstRoutenTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Routen"); }

    [TestCase("Meine Routen speichern")]
    [TestCase("Abstand der Punkte")]
    [TestCase("Auch auf dem Server speichern")]
    [TestCase("MEINE ROUTEN")]
    public void Routen_zeigt(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Routen");
}

/// <summary>Tab „Konto" (bis 31.12.2026 „Anmeldung" und die Menüseite „Konto").</summary>
[TestFixture]
public class EinstKontoTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Konto"); }

    [TestCase("Konto anlegen oder anmelden")]
    [TestCase("Anmelden")]
    [TestCase("Registrieren")]
    [TestCase("Meine Daten auf dem Server löschen")]
    [TestCase("Über")]
    [TestCase("Version")]
    [TestCase("Server")]
    public void Konto_zeigt(string label)
        => Assert.That(DaText(label), Is.True, $"'{label}' fehlt im Tab Konto");
}

/// <summary>Funktional: Einheiten umschalten (metrisch ↔ imperial) wirkt auf die Anzeige.</summary>
[TestFixture]
public class EinheitenFunktionTests : AppBasis
{
    [OneTimeSetUp]
    public void Auf() { Neustart(); EinstTab("Allgemein"); }

    [Test]
    public void Einheiten_lassen_sich_umschalten()
    {
        Assert.That(DaText("Metrisch"), Is.True, "Start sollte metrisch sein");
        TapText("Einstellung der Einheiten");
        Warte(600);
        Assert.That(DaText("Imperial"), Is.True, "nach Umschalten sollte Imperial stehen");
        TapText("Einstellung der Einheiten");   // zurück auf metrisch (Standard)
        Warte(600);
        Assert.That(DaText("Metrisch"), Is.True, "sollte wieder metrisch sein");
    }
}
