"""Sucht den Simulator für die Store-Bilder und gibt seine UDID aus.

Aufruf: xcrun simctl list devices available -j | python3 geraet.py iphone|ipad
"""
import json
import re
import sys

# Apple verlangt Bilder der größten Anzeige: iPhone Pro Max und iPad 13 Zoll; kleinere Geräte bekommen sie verkleinert.
MUSTER = {"iphone": r"iPhone \d+ Pro Max$", "ipad": r"iPad Pro 13-inch"}


def waehlen(liste, art):
    funde = []
    for laufzeit, geraete in liste["devices"].items():
        m = re.search(r"iOS-(\d+)-(\d+)", laufzeit)
        if m:
            funde += [((int(m[1]), int(m[2])), g["name"], g["udid"]) for g in geraete if re.match(MUSTER[art], g["name"])]
    return max(funde) if funde else None


if __name__ == "__main__":
    fund = waehlen(json.load(sys.stdin), sys.argv[1])
    if not fund:
        sys.exit(f"Kein Simulator für {sys.argv[1]} gefunden ({MUSTER[sys.argv[1]]})")
    (gross, klein), name, udid = fund
    sys.stderr.write(f"{sys.argv[1]}: {name}, iOS {gross}.{klein}\n")
    sys.stdout.write(udid + "\n")
