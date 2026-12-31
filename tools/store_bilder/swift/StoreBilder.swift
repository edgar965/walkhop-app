import XCTest

/// Je Sprache eine Methode; jede legt fünf Bilder ab. Eine weitere Sprache ist hier eine Zeile und
/// in pruefen.py ein Eintrag in SPRACHEN.
@MainActor
final class StoreBilder: XCTestCase {
    func testDeutsch() throws { try Aufnahme(sprache: "de", land: "DE").alles() }

    func testEnglisch() throws { try Aufnahme(sprache: "en", land: "US").alles() }
}
