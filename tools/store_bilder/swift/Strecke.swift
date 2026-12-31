import CoreLocation
import XCTest

/// Standort und Fußweg für die Bilder: Tour 1248 „Wanderung von Wannsee nach Potsdam“.
///
/// Der Startpunkt liegt auf der Tourlinie, die nächste andere Tour ist 334 m entfernt: Ein Tipp in die Kartenmitte
/// trifft also nur diese. Die Wegpunkte sind die Punkte 75 bis 91 der Route aus /navi/trace.json (31.12.2026);
/// 71 m hinter dem letzten kommt die einzige Abbiegung der Gegend („Rechts abbiegen“).
@MainActor
enum Strecke {
    static let start = CLLocationCoordinate2D(latitude: 52.412130, longitude: 13.158680)

    private static let weg: [(Double, Double)] = [
        (52.412205, 13.158613), (52.412090, 13.158356), (52.411941, 13.158091), (52.411854, 13.157977),
        (52.411798, 13.157900), (52.411696, 13.157762), (52.411635, 13.157641), (52.411534, 13.157356),
        (52.411480, 13.157223), (52.411261, 13.156880), (52.410825, 13.156314), (52.410618, 13.156086),
        (52.408249, 13.153481), (52.407219, 13.152380), (52.406206, 13.151607), (52.405088, 13.149994),
        (52.404858, 13.149840),
    ]

    /// Kleine Schritte: Bei Sprüngen über 150 m trennt die App die gelaufene Spur (GpsFilter.SpurTrennMeter).
    private static let schrittMeter = 20.0

    static func stehen() { melden(start, kurs: -1, tempo: 0) }

    /// Läuft den Weg ab, etwa eine Minute lang.
    static func gehen() {
        for (von, bis) in zip(weg, weg.dropFirst()) {
            let a = CLLocation(latitude: von.0, longitude: von.1)
            let b = CLLocation(latitude: bis.0, longitude: bis.1)
            let schritte = max(1, Int((a.distance(from: b) / schrittMeter).rounded(.up)))
            let kurs = richtung(von, bis)
            for i in 1...schritte {
                let anteil = Double(i) / Double(schritte)
                let punkt = CLLocationCoordinate2D(latitude: von.0 + (bis.0 - von.0) * anteil,
                                                   longitude: von.1 + (bis.1 - von.1) * anteil)
                melden(punkt, kurs: kurs, tempo: 1.4)
                Thread.sleep(forTimeInterval: 0.8)
            }
        }
    }

    private static func melden(_ punkt: CLLocationCoordinate2D, kurs: Double, tempo: Double) {
        let ort = CLLocation(coordinate: punkt, altitude: 45, horizontalAccuracy: 5, verticalAccuracy: 5,
                             course: kurs, speed: tempo, timestamp: Date())
        XCUIDevice.shared.location = XCUILocation(location: ort)
    }

    private static func richtung(_ von: (Double, Double), _ bis: (Double, Double)) -> Double {
        let ost = (bis.1 - von.1) * cos(von.0 * .pi / 180)
        let nord = bis.0 - von.0
        let grad = atan2(ost, nord) * 180 / .pi
        return grad < 0 ? grad + 360 : grad
    }
}
