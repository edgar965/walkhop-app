"""Prüft die aufgenommenen PNG: vollzählig, von Apple angenommene Größe, keine zwei gleich.

Aufruf: python3 pruefen.py <Ordner>   (Dateien: <sprache>_<gerät>_<nr>_<name>.png)
"""
import hashlib
import pathlib
import struct
import sys

SPRACHEN = ("de", "en")
BILDER = 5
# App Store Connect, „Screenshot specifications“, nachgelesen am 31.12.2026 (Hochformat)
GROESSEN = {
    "iphone": {(1320, 2868), (1290, 2796), (1260, 2736)},
    "ipad": {(2064, 2752), (2048, 2732)},
}


def groesse(datei):
    kopf = datei.read_bytes()[:24]
    if kopf[:8] != b"\x89PNG\r\n\x1a\n":
        return None
    return struct.unpack(">II", kopf[16:24])


def maengel(ordner):
    funde, gesehen = [], {}
    for sprache in SPRACHEN:
        for geraet, erlaubt in GROESSEN.items():
            for nr in range(1, BILDER + 1):
                dateien = sorted(ordner.glob(f"{sprache}_{geraet}_{nr}_*.png"))
                if len(dateien) != 1:
                    funde.append(f"{sprache}/{geraet}: Bild {nr} fehlt")
                    continue
                datei = dateien[0]
                if groesse(datei) not in erlaubt:
                    funde.append(f"{datei.name}: Größe {groesse(datei)} nimmt Apple nicht an")
                summe = hashlib.sha256(datei.read_bytes()).hexdigest()
                if summe in gesehen:
                    funde.append(f"{datei.name}: gleich wie {gesehen[summe]}")
                gesehen[summe] = datei.name
    return funde


if __name__ == "__main__":
    funde = maengel(pathlib.Path(sys.argv[1]))
    for fund in funde:
        sys.stdout.write(f"::error::{fund}\n")
    sys.exit(1 if funde else 0)
