"""Legt die Store-Bilder in den App-Store-Eintrag, der gerade vorbereitet wird. Reicht nichts zur Prüfung ein.

Aufruf: python hochladen.py <Bilderordner> <App-Kennung> [--schreiben] [--ersetzen]
  <Bilderordner>/<sprache>/<gerät>_<nr>_<name>.jpg, so wie aufnehmen.sh sie ablegt
  ohne --schreiben   nur prüfen: Eintrag, Sprachen, Geräteklassen, schon vorhandene Bilder
  --ersetzen         vorhandene Bilder derselben Sprache und Geräteklasse abhängen (sie bleiben in der Bibliothek)
Umgebung: ASC_KEY_ID, ASC_ISSUER_ID und ASC_PRIVATE_KEY (Inhalt der .p8). Pakete: requests, pyjwt[crypto], pillow
"""
import argparse
import logging
import os
import pathlib
import sys
import time

from katalog import ART, Katalog
from PIL import Image
from zugang import AppleFehler, Zugang

log = logging.getLogger("store_bilder")
BEARBEITBAR = {"PREPARE_FOR_SUBMISSION", "DEVELOPER_REJECTED", "REJECTED", "METADATA_REJECTED", "INVALID_BINARY"}


class Hochladen:
    def __init__(self, zugang, kennung, ordner):
        self._apple = zugang
        self._kennung = kennung
        self._ordner = ordner
        self._app = None
        self._plan = {}      # (Lokalisierung, Geräteklasse) -> Bilder in Reihenfolge
        self._alt = {}       # (Lokalisierung, Geräteklasse) -> vorhandene Platzierungen
        self._namen = {}     # Lokalisierung -> z. B. de-DE

    def pruefen(self):
        """Liest alles, was das Hochladen braucht, und sammelt die Hindernisse. Schreibt nichts."""
        maengel = []
        apps = self._apple.lesen("/v1/apps", filter={"filter[bundleId]": self._kennung})
        self._app = next((a["id"] for a in apps if a["attributes"]["bundleId"] == self._kennung), None)
        if not self._app:
            return [f"Keine App mit der Kennung {self._kennung}"]
        version = self._version()
        if not version:
            return ["Keine iOS-Version in Vorbereitung; in App Store Connect erst eine anlegen"]
        lokal = self._apple.lesen(f"/v1/appStoreVersions/{version}/appStoreVersionLocalizations")
        self._namen = {z["id"]: z["attributes"]["locale"] for z in lokal}
        log.info("Sprachen im Eintrag: %s", ", ".join(sorted(self._namen.values())))

        katalog = Katalog(self._apple)
        for bild in sorted(self._ordner.glob("*/*.jpg")):
            sprache = bild.parent.name
            ziele = [k for k, name in self._namen.items() if name.split("-")[0] == sprache]
            if not ziele:
                maengel.append(f"Sprache {sprache} fehlt im App-Store-Eintrag")
            with Image.open(bild) as offen:
                groesse = offen.size
            gruppen = katalog.gruppen(*groesse)
            if len(gruppen) != 1:
                maengel.append(f"{sprache}/{bild.name} ({groesse[0]} x {groesse[1]}): Geräteklasse unklar {gruppen}")
                continue
            for ziel in ziele:
                self._plan.setdefault((ziel, gruppen[0]), []).append(bild)
        if not self._plan and not maengel:
            maengel.append(f"Keine Bilder in {self._ordner}")

        for (ziel, gruppe), bilder in self._plan.items():
            filter_ = {"filter[placementType]": ART, "filter[placementGroup]": gruppe}
            alt = self._apple.lesen(f"/v1/appStoreVersionLocalizations/{ziel}/placements", filter=filter_)
            self._alt[ziel, gruppe] = [a["id"] for a in alt]
            log.info("%s %s: %d neue Bilder, %d vorhanden", self._namen[ziel], gruppe, len(bilder), len(alt))
            if len(bilder) > katalog.hoechstens(gruppe):
                maengel.append(f"{gruppe}: {len(bilder)} Bilder, erlaubt sind {katalog.hoechstens(gruppe)}")
        return sorted(set(maengel))

    def vorhandene(self):
        return sum(len(alt) for alt in self._alt.values())

    def schreiben(self):
        """Erst alle Bilder in die Bibliothek, dann die Plätze: Scheitert ein Bild, bleibt der Eintrag, wie er war."""
        bibliothek = self._apple.lesen(f"/v1/apps/{self._app}/assetLibrary")["id"]
        fertig = {b: self._bild(bibliothek, b) for b in sorted({b for bilder in self._plan.values() for b in bilder})}
        for (ziel, gruppe), bilder in self._plan.items():
            for alt in self._alt[ziel, gruppe]:
                self._apple.loeschen("appAssetLibraryPlacements", alt)
            ort = {"type": "appStoreVersionLocalizations", "id": ziel}
            plaetze = []
            for bild in bilder:
                platz = self._apple.anlegen(
                    "appAssetLibraryPlacements", {"placementType": ART, "placementGroup": gruppe},
                    {"image": {"type": "appAssetLibraryImages", "id": fertig[bild]}, "appStoreVersionLocalization": ort})
                plaetze.append(platz["id"])
            self._apple.anlegen(
                "appAssetLibraryPlacementOrderingRequests", {"placementGroup": gruppe},
                {"orderedPlacements": [{"type": "appAssetLibraryPlacements", "id": p} for p in plaetze],
                 "appStoreVersionLocalization": ort})
            self._nachlesen(ziel, gruppe, plaetze)

    def _version(self):
        funde = self._apple.lesen(f"/v1/apps/{self._app}/appStoreVersions", filter={"filter[platform]": "IOS"})
        for fund in funde:
            a = fund["attributes"]
            stand = a.get("appVersionState") or a.get("appStoreState")
            log.info("Version %s: %s", a["versionString"], stand)
            if stand in BEARBEITBAR:
                return fund["id"]
        return None

    def _bild(self, bibliothek, datei):
        inhalt = datei.read_bytes()
        name = f"{datei.parent.name}_{datei.name}"
        eintrag = self._apple.anlegen(
            "appAssetLibraryImages",
            {"fileName": name, "fileSize": len(inhalt), "category": "APP_SCREENSHOTS_AND_PREVIEWS",
             "referenceName": name.removesuffix(".jpg")},
            {"assetLibrary": {"type": "appAssetLibraries", "id": bibliothek}})
        self._apple.teile_senden(eintrag["attributes"]["uploadOperations"], inhalt)
        self._apple.aendern("appAssetLibraryImages", eintrag["id"], {"uploaded": True})
        for _ in range(60):
            stand = self._apple.lesen(f"/v1/appAssetLibraryImages/{eintrag['id']}")["attributes"]
            if stand["state"] == "FAILED":
                raise AppleFehler(f"{name}: {stand.get('stateDetails')}")
            if stand["state"] not in ("AWAITING_UPLOAD", "UPLOAD_COMPLETE"):
                log.info("%s liegt in der Bibliothek", name)
                return eintrag["id"]
            time.sleep(5)
        raise AppleFehler(f"{name}: Apple verarbeitet das Bild seit 5 min")

    def _nachlesen(self, ziel, gruppe, erwartet):
        filter_ = {"filter[placementType]": ART, "filter[placementGroup]": gruppe, "sort": "placementGroupPosition"}
        da = [p["id"] for p in self._apple.lesen(f"/v1/appStoreVersionLocalizations/{ziel}/placements", filter=filter_)]
        if da != erwartet:
            raise AppleFehler(f"{self._namen[ziel]} {gruppe}: Reihenfolge oder Anzahl stimmt nicht")
        log.info("%s %s: %d Bilder im Eintrag, Reihenfolge stimmt", self._namen[ziel], gruppe, len(da))


def main():
    leser = argparse.ArgumentParser()
    leser.add_argument("ordner", type=pathlib.Path)
    leser.add_argument("kennung")
    leser.add_argument("--schreiben", action="store_true")
    leser.add_argument("--ersetzen", action="store_true")
    wahl = leser.parse_args()
    logging.basicConfig(level=logging.INFO, format="%(message)s", stream=sys.stdout)

    umgebung = os.environ
    zugang = Zugang(umgebung["ASC_KEY_ID"], umgebung["ASC_ISSUER_ID"], umgebung["ASC_PRIVATE_KEY"])
    lauf = Hochladen(zugang, wahl.kennung, wahl.ordner)
    try:
        maengel = lauf.pruefen()
        if lauf.vorhandene() and not wahl.ersetzen:
            maengel.append(f"{lauf.vorhandene()} Bilder sind schon im Eintrag; ersetzen nur mit --ersetzen")
        for mangel in maengel:
            log.error("::error::%s", mangel)
        if maengel:
            return 1
        if wahl.schreiben:
            lauf.schreiben()
        else:
            log.info("Nur geprüft, nichts hochgeladen")
    except AppleFehler as fehler:
        log.error("::error::%s", fehler)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
