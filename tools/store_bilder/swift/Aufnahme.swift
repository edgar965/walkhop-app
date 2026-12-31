import XCTest

/// Bedient die App in einer Sprache und legt die fünf Bilder ab. Die App selbst bleibt unverändert:
/// Sprache, Tagfarben und „Ersteinrichtung erledigt“ kommen als Startargumente (iOS legt sie über die Einstellungen).
@MainActor
final class Aufnahme {
    private let app: XCUIApplication
    /// Abfragen von iOS gehören dem Startbildschirm, nicht der App.
    private let system = XCUIApplication(bundleIdentifier: "com.apple.springboard")
    private let sprache: String
    private let geraet: String
    private let ordner: URL

    init(sprache: String, land: String) throws {
        let umgebung = ProcessInfo.processInfo.environment   // setzt aufnehmen.sh über TEST_RUNNER_…
        let kennung = try XCTUnwrap(umgebung["APP_KENNUNG"], "APP_KENNUNG fehlt")
        self.sprache = sprache
        geraet = try XCTUnwrap(umgebung["GERAET"], "GERAET fehlt")
        ordner = URL(fileURLWithPath: try XCTUnwrap(umgebung["BILD_ORDNER"], "BILD_ORDNER fehlt"))
        app = XCUIApplication(bundleIdentifier: kennung)
        app.launchArguments = [
            "-sprache", sprache, "-navi_sprache", sprache, "-erstkonfig_erledigt", "YES", "-farbmodus", "tag",
            "-routen_speichern", "NO",   // sonst zeigt die zweite Sprache den Weg der ersten als gelbe Linie
            "-AppleLanguages", "(\(sprache))", "-AppleLocale", "\(sprache)_\(land)",
        ]
        app.launchEnvironment = ["TZ": Self.zeitzoneMitNeunUhr()]
    }

    func alles() throws {
        do {
            try ablauf()
        } catch {
            // Damit ein gescheiterter Lauf zeigt, was auf dem Schirm stand, ohne ihn zu wiederholen.
            try? app.debugDescription.write(to: ziel("baum", "txt"), atomically: true, encoding: .utf8)
            try? XCUIScreen.main.screenshot().pngRepresentation.write(to: ziel("fehler", "png"))
            throw error
        }
    }

    private func ablauf() throws {
        XCUIDevice.shared.orientation = .portrait
        Strecke.stehen()
        app.launch()
        _ = try element("kopf_menue", 120)
        erlaubnisGeben()
        try foto("1_karte", mindestens: 25)   // Kacheln und Touren kommen vom Server

        try tippen("osm_griff")
        try foto("5_suche")
        try tippen("osm_griff")
        Thread.sleep(forTimeInterval: 2)

        try tourOeffnen()
        try foto("2_tour", mindestens: 6)

        try tippen("osm_dialog_navi")
        _ = try element("navi_zentrieren", 60)
        erlaubnisGeben()   // Mitteilungen
        _ = try element("navi_anweisung", 60)
        try foto("3_route", mindestens: 10)

        try tippen("navi_zentrieren")
        Strecke.gehen()
        try foto("4_navigation", mindestens: 6)

        // Die nächste Sprache soll ohne laufende Navigation starten.
        try tippen("navi_stop_peek")
        Thread.sleep(forTimeInterval: 2)
        app.terminate()
    }

    /// Touren öffnen sich nur über ihre Linie. Die Karte steht mittig auf dem Standort, und der liegt auf der Linie.
    private func tourOeffnen() throws {
        let oben = try element("kopf_menue", 10).frame.maxY + 12   // unterer Innenabstand in Kopfleiste.xaml
        let unten = try element("osm_griff", 10).frame.maxY
        let mitteX = app.windows.firstMatch.frame.midX
        // Kleine Versätze, falls die Mitte um ein paar Punkte anders liegt; die nächste andere Tour ist 57 Punkte weg.
        for (dx, dy) in [(0, 0), (0, -10), (0, 10), (-10, 0), (10, 0), (0, -20), (0, 20)] {
            app.coordinate(withNormalizedOffset: .zero)
                .withOffset(CGVector(dx: mitteX + CGFloat(dx), dy: (oben + unten) / 2 + CGFloat(dy)))
                .tap()
            if suche("osm_dialog_navi").waitForExistence(timeout: 6) { return }
        }
        throw Fehler.fehlt("Tour-Fenster nach Tipp in die Kartenmitte")
    }

    // ---- Helfer ----

    private enum Fehler: Error { case fehlt(String) }

    private func suche(_ id: String) -> XCUIElement {
        app.descendants(matching: .any).matching(identifier: id).firstMatch
    }

    private func element(_ id: String, _ sekunden: TimeInterval) throws -> XCUIElement {
        let gefunden = suche(id)
        guard gefunden.waitForExistence(timeout: sekunden) else { throw Fehler.fehlt(id) }
        return gefunden
    }

    /// Über die Koordinate: Bei Flächen mit Tipp-Geste hält XCUITest das Element sonst teils für nicht antippbar.
    private func tippen(_ id: String) throws {
        try element(id, 20).coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5)).tap()
    }

    /// Wartet, bis dreimal dasselbe Bild kommt (Kacheln geladen, Animation vorbei), höchstens eine Minute.
    /// Geht erst jetzt eine Abfrage von iOS auf, wird sie weggetippt: Am 31.12.2026 lag die zu den Mitteilungen auf dem
    /// iPad über dem Navigationsbild, weil sie nach dem Warten in ablauf() kam.
    private func foto(_ name: String, mindestens: TimeInterval = 2) throws {
        Thread.sleep(forTimeInterval: mindestens)
        let ende = Date().addingTimeInterval(60)
        var bild = XCUIScreen.main.screenshot().pngRepresentation
        var gleich = 0
        while gleich < 2 && Date() < ende {
            if system.alerts.firstMatch.exists { erlaubnisGeben() }
            Thread.sleep(forTimeInterval: 3)
            let neu = XCUIScreen.main.screenshot().pngRepresentation
            gleich = neu == bild ? gleich + 1 : 0
            bild = neu
        }
        if gleich < 2 { print("Hinweis: \(sprache) \(geraet) \(name) kam nicht zur Ruhe") }
        if system.alerts.firstMatch.exists { throw Fehler.fehlt("freie Sicht für \(name)") }
        try bild.write(to: ziel(name, "png"))
    }

    private func ziel(_ name: String, _ endung: String) -> URL {
        ordner.appendingPathComponent("\(sprache)_\(geraet)_\(name).\(endung)")
    }

    /// Tippt Abfragen von iOS (Standort, Mitteilungen) weg.
    private func erlaubnisGeben() {
        let ja = ["Allow While Using App", "Beim Verwenden der App erlauben", "Allow", "Erlauben", "OK"]
        for _ in 0..<3 {
            guard system.alerts.firstMatch.waitForExistence(timeout: 5) else { return }
            let knopf = system.alerts.buttons.matching(NSPredicate(format: "label IN %@", ja)).firstMatch
            guard knopf.exists else { return }
            knopf.tap()
        }
    }

    /// Die Statusleiste zeigt fest 9:41, die Ankunftszeit rechnet die App aus der echten Uhr. Darum bekommt sie eine
    /// Zeitzone, in der es gerade 9 Uhr ist. „Etc/GMT-3“ liegt drei Stunden VOR UTC.
    private static func zeitzoneMitNeunUhr() -> String {
        let stunde = Int(Date().timeIntervalSince1970) / 3600 % 24
        var versatz = (9 - stunde + 24) % 24
        if versatz > 12 { versatz -= 24 }
        return versatz >= 0 ? "Etc/GMT-\(versatz)" : "Etc/GMT+\(-versatz)"
    }
}
