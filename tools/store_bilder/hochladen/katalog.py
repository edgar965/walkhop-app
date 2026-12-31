"""Apples Verzeichnis, welche Bildgröße zu welcher Geräteklasse gehört. Wird bei jedem Lauf neu gelesen, weil Apple
neue Geräte dort ohne Ankündigung ergänzt („Discovering asset specifications“)."""

ART = "APP_SCREENSHOT"


class Katalog:
    def __init__(self, zugang):
        eintraege = zugang.lesen("/v1/appAssetLibraryRefData")
        self._daten = eintraege[0]["attributes"]

    def gruppen(self, breite, hoehe):
        """Geräteklassen, die ein Bild genau dieser Größe annehmen."""
        passend = set()
        for spec in self._daten["imageSpecs"]:
            m = spec["dimensions"]
            if (m["minWidth"] <= breite <= m["maxWidth"] and m["minHeight"] <= hoehe <= m["maxHeight"]
                    and ART in spec["compatiblePlacementTypes"]):
                passend.add(spec["specId"])
        art = next(a for a in self._daten["placementTypes"] if a["placementTypeId"] == ART)
        return sorted(z["placementGroupId"] for z in art["specMappings"] if passend & set(z["specs"]))

    def hoechstens(self, gruppe):
        """So viele Bilder nimmt die Geräteklasse je Sprache."""
        for merkmal in self._daten["features"]:
            if merkmal["featureId"] != "APP_STORE_VERSIONS":
                continue
            for regel in merkmal["placementPolicies"]:
                for grenze in regel["groupLimits"] if regel["placementType"] == ART else []:
                    if gruppe in grenze["groupIds"]:
                        return grenze["maxCount"]
        return 0
