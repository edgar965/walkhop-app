"""Baut die grobe Grundkarte für unterwegs ohne Internet: WalkHop/Resources/Europa/europakarte.dat.

Quelle: Natural Earth (gemeinfrei, naturalearthdata.com), GeoJSON aus nvkelso/natural-earth-vector.
Aufruf: python tools/europakarte_bauen.py <Ordner mit den ne_*.geojson>   (braucht shapely)

Format (gzip): "EUK1", dann Einträge bis Dateiende. Eintrag: Art (1 Byte), Stufe (1 Byte), dann
  Flächen/Linien: Anzahl Ringe, je Ring Anzahl Punkte und Punkte als Differenzen;
  Orte: Name (Länge, UTF-8), ein Punkt.
Zahlen als varint, Differenzen zickzack, Koordinaten in 1/10000 Grad (lon, lat). Lesen: Services/EuropaDaten.cs.
"""
import gzip
import json
import sys
from pathlib import Path

from shapely import make_valid
from shapely.geometry import box, shape

LAND_GROB, LAND_FEIN, SEE, GRENZE, STRASSE, ORT = range(6)
# Europa mit Island, Azoren, Kanaren, Türkei
EUROPA = box(-32, 27, 45, 72)
EINHEIT = 10_000
ZIEL = Path(__file__).resolve().parent.parent / "WalkHop/Resources/Europa/europakarte.dat"


def varint(n):
    aus = bytearray()
    while n > 127:
        aus.append(n & 127 | 128)
        n >>= 7
    aus.append(n)
    return bytes(aus)


def zickzack(n):
    return varint(n << 1 if n >= 0 else (-n << 1) - 1)


def punkte(koordinaten):
    ganz = []
    for p in koordinaten:
        q = (round(p[0] * EINHEIT), round(p[1] * EINHEIT))
        if not ganz or q != ganz[-1]:
            ganz.append(q)
    aus, x, y = bytearray(varint(len(ganz))), 0, 0
    for px, py in ganz:
        aus += zickzack(px - x) + zickzack(py - y)
        x, y = px, py
    return bytes(aus)


def teile(geom, typ):
    if geom.is_empty:
        return []
    if geom.geom_type == typ:
        return [geom]
    return [t for g in getattr(geom, "geoms", []) for t in teile(g, typ)]


def flaeche(art, geom):
    return b"".join(
        bytes([art, 0]) + varint(1 + len(p.interiors)) + punkte(p.exterior.coords)
        + b"".join(punkte(r.coords) for r in p.interiors)
        for p in teile(geom, "Polygon"))


def linie(art, stufe, geom):
    return b"".join(bytes([art, stufe]) + varint(1) + punkte(t.coords) for t in teile(geom, "LineString"))


def lies(ordner, name):
    for f in json.loads((ordner / f"ne_{name}.geojson").read_text(encoding="utf-8"))["features"]:
        if f["geometry"]:
            yield f["properties"], shape(f["geometry"])


def zellen(geom, schritt, grenze):
    """Zerlegt große Flächen, damit eine Kachel nur ihre Umgebung zeichnet. Etwas Überlappung gegen Haarlinien."""
    w, s, o, n = grenze
    for x in range(w, o, schritt):
        for y in range(s, n, schritt):
            stueck = geom.intersection(box(x - 0.01, y - 0.01, x + schritt + 0.01, y + schritt + 0.01))
            if not stueck.is_empty:
                yield stueck


def bauen(ordner):
    teile_ = {}

    def dazu(name, daten):
        teile_[name] = teile_.get(name, b"") + daten

    for _, g in lies(ordner, "50m_land"):
        for z in zellen(make_valid(make_valid(g).simplify(0.03)), 30, (-180, -90, 180, 90)):
            dazu("Land grob", flaeche(LAND_GROB, z))
    for _, g in lies(ordner, "10m_land"):
        g = make_valid(make_valid(g).intersection(EUROPA).simplify(0.0015))
        for z in zellen(g, 5, (-35, 25, 45, 75)):
            dazu("Land fein", flaeche(LAND_FEIN, z))
    for _, g in lies(ordner, "10m_lakes"):
        g = make_valid(g)
        if g.intersects(EUROPA) and g.area > 0.002:
            dazu("Seen", flaeche(SEE, make_valid(g.simplify(0.003))))
    for _, g in lies(ordner, "10m_admin_0_boundary_lines_land"):
        # Stufe 1 = in Europa, 0 = übrige Welt (nur grob)
        innen = g.intersection(EUROPA)
        dazu("Grenzen", linie(GRENZE, 1, innen.simplify(0.003)))
        dazu("Grenzen", linie(GRENZE, 0, g.difference(EUROPA).simplify(0.05)))
    for p, g in lies(ordner, "10m_roads"):
        if p["featurecla"] == "Ferry" or p["type"] in ("Ferry Route", "Ferry, seasonal", "Track", "Unknown"):
            continue
        innen = g.intersection(EUROPA)
        if not innen.is_empty:
            stufe = 0 if p["expressway"] or p["type"] == "Major Highway" else 1
            dazu("Straßen", linie(STRASSE, stufe, innen.simplify(0.002)))
    orte = []
    for p, g in lies(ordner, "10m_populated_places"):
        if g.intersects(EUROPA) or p["SCALERANK"] <= 1:
            # Stufe = Zoom, ab dem der Ort erscheint
            stufe = min(9, max(3, int(p["SCALERANK"]) + 2))
            orte.append((stufe, -p["POP_MAX"], p.get("NAME_DE") or p["NAME"], g))
    orte.sort(key=lambda o: o[:3])
    for stufe, _, name, g in orte:
        n = name.encode("utf-8")
        dazu("Orte", bytes([ORT, stufe]) + varint(len(n)) + n
             + zickzack(round(g.x * EINHEIT)) + zickzack(round(g.y * EINHEIT)))
    for name, d in teile_.items():
        print(f"{name}: {len(d) / 1024:.0f} KB")
    ZIEL.write_bytes(gzip.compress(b"EUK1" + b"".join(teile_.values()), 9, mtime=0))
    print(f"{ZIEL.name}: {ZIEL.stat().st_size / 1024:.0f} KB, {len(orte)} Orte")


if __name__ == "__main__":
    bauen(Path(sys.argv[1]))
