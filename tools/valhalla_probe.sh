#!/bin/bash
# Rechnet im iOS-Simulator Routen mit dem Live-Straßennetz von Lanzarote, über dieselbe C-Hülle und
# dieselben Vorgaben wie die App. Vorher: tools/valhalla_ios.sh. Scheitert das, gibt es keinen Upload.
set -euo pipefail

SERVER=https://walkhop.com
P=$(mktemp -d "$PWD/native/ios/probe.XXXXXX")

curl -fsS "$SERVER/navi/karten.json" -o "$P/karten.json"
URL=$(python3 -c "
import json,sys
r=[x for x in json.load(open(sys.argv[1]))['regionen'] if x['id']=='kanaren-lanzarote'][0]['routing']
assert r['fassung']=='valhalla-3', r['fassung']
print(r['netz']['url'], r['netz']['sha256'])" "$P/karten.json")
read -r PFAD SHA <<< "$URL"
curl -fsS "$SERVER$PFAD" -o "$P/netz.tar.gz"
echo "$SHA  $P/netz.tar.gz" | shasum -a 256 -c -
gunzip "$P/netz.tar.gz"

GERAET=$(xcrun simctl list devices available -j | python3 -c "
import json,sys
d=json.load(sys.stdin)['devices']
print([g['udid'] for k in sorted(d) if 'iOS' in k for g in d[k] if g['name'].startswith('iPhone')][-1])")
echo "Simulator $GERAET"
xcrun simctl bootstatus "$GERAET" -b > /dev/null
# Wie ValhallaZeitzonen.Bereitstellen
TZ_ZIEL="$(xcrun simctl getenv "$GERAET" HOME)/Library/tzdata"
mkdir -p "$TZ_ZIEL"
tar xf native/ios/tzdata.tar -C "$TZ_ZIEL"
echo "Zeitzonen in $TZ_ZIEL"

python3 - "$P" "$GERAET" native/ios/probe <<'PY'
import json
import subprocess
import sys

ordner, geraet, programm = sys.argv[1:]

# Pfade wie ValhallaGeraet.Konfiguration
konfig = json.load(open("native/valhalla.json"))
netz = konfig["mjolnir"]
netz["tile_extract"] = ordner + "/netz.tar"
for name in ("tile_dir", "admin", "timezone", "traffic_extract", "transit_dir", "landmarks"):
    netz[name] = ""
konfig["additional_data"]["elevation"] = ""
json.dump(konfig, open(ordner + "/valhalla.json", "w"))


def rechne(art, anfrage):
    json.dump(anfrage, open(ordner + "/anfrage.json", "w"))
    lauf = subprocess.run(
        ["xcrun", "simctl", "spawn", geraet, programm, ordner + "/valhalla.json", ordner + "/anfrage.json", art],
        capture_output=True, text=True, timeout=600)   # langsame GitHub-Rechner: 120 s reichten am 27.12.2026 nicht
    # Valhalla schreibt sein Protokoll ebenfalls nach stdout; die Antwort ist die Zeile mit „trip“.
    for zeile in lauf.stdout.splitlines():
        if zeile.startswith('{"trip"'):
            return json.loads(zeile)["trip"]
    sys.exit(f"{art}: keine Route (Code {lauf.returncode})\n{lauf.stdout[-1500:]}\n{lauf.stderr[-1500:]}")


def punkte(text):
    aus, i, wert = [], 0, [0, 0]
    while i < len(text):
        for k in (0, 1):
            zahl = schub = 0
            while True:
                b = ord(text[i]) - 63
                i += 1
                zahl |= (b & 31) << schub
                schub += 5
                if b < 32:
                    break
            wert[k] += ~(zahl >> 1) if zahl & 1 else zahl >> 1
        aus.append({"lat": wert[0] / 1e6, "lon": wert[1] / 1e6})
    return aus


def pruefe(name, ist, soll):
    print(f"{name}: {ist:.2f} km, erwartet {soll:.2f} km")
    # Spielraum für ein erneuertes Straßennetz; ein falsches Kachelformat liefert gar keine Route.
    if abs(ist - soll) > 0.05 * soll:
        sys.exit("Strecke weicht ab")


ORTE = {"Playa Blanca": (28.8640, -13.8280), "Arrecife": (28.9630, -13.5477),
        "Haria": (29.1457, -13.4990), "Famara": (29.1150, -13.5650)}
# km gemessen am 27.12.2026 mit pyvalhalla 3.9.3 auf demselben Netz.
for von, nach, art, km in (("Playa Blanca", "Arrecife", "auto", 39.16), ("Arrecife", "Famara", "bicycle", 21.31),
                           ("Haria", "Famara", "pedestrian", 10.08)):
    trip = rechne("route", {
        "locations": [{"lat": ORTE[o][0], "lon": ORTE[o][1]} for o in (von, nach)],
        "costing": art, "language": "de-DE", "units": "kilometers"})
    pruefe(f"{art} {von} - {nach}", trip["summary"]["length"], km)
    print("  ", trip["legs"][0]["maneuvers"][0]["instruction"])

# Abgleich einer aufgezeichneten Spur (Touren): die letzte Route als Spur
spur = punkte(trip["legs"][0]["shape"])
schritt = max(1, len(spur) // 600)
trip = rechne("trace", {"shape": spur[::schritt] + [spur[-1]], "costing": "pedestrian", "shape_match": "map_snap",
                        "language": "de-DE", "units": "kilometers"})
pruefe("Spur-Abgleich", trip["summary"]["length"], 10.08)
PY
xcrun simctl shutdown "$GERAET" || true
rm -rf "$P"
