"""Zugang zur App Store Connect API: Anmeldung per Schlüssel, Lesen mit Blättern, Schreiben, lesbare Fehler."""
import time

import jwt
import requests

WURZEL = "https://api.appstoreconnect.apple.com"


class AppleFehler(RuntimeError):
    """Apple hat eine Anfrage abgelehnt; der Text nennt Code und Grund."""


class Zugang:
    def __init__(self, schluessel_id, aussteller, schluessel):
        self._schluessel_id = schluessel_id
        self._aussteller = aussteller
        self._schluessel = schluessel
        self._marke, self._bis = "", 0.0

    def _kopf(self):
        # Apple nimmt Anmeldungen bis 20 min Laufzeit an; eine Minute vorher kommt eine neue.
        if time.time() > self._bis - 60:
            jetzt = int(time.time())
            self._bis = jetzt + 900
            inhalt = {"iss": self._aussteller, "iat": jetzt, "exp": jetzt + 900, "aud": "appstoreconnect-v1"}
            self._marke = jwt.encode(inhalt, self._schluessel, algorithm="ES256", headers={"kid": self._schluessel_id})
        return {"Authorization": f"Bearer {self._marke}"}

    def _anfrage(self, methode, url, **mehr):
        antwort = requests.request(methode, url, headers=self._kopf(), timeout=60, **mehr)
        if antwort.ok:
            return antwort.json() if antwort.content else {}
        try:
            gruende = "; ".join(f"{f.get('code')}: {f.get('detail')}" for f in antwort.json()["errors"])
        except (ValueError, KeyError):
            gruende = antwort.text[:300]
        raise AppleFehler(f"{methode} {url.removeprefix(WURZEL).split('?')[0]} -> {antwort.status_code} {gruende}")

    def lesen(self, pfad, **filter_):
        """Ein Datensatz (dict) oder alle Seiten einer Liste."""
        seite = self._anfrage("GET", WURZEL + pfad, params=filter_.get("filter"))
        daten = seite["data"]
        while isinstance(daten, list) and seite.get("links", {}).get("next"):
            seite = self._anfrage("GET", seite["links"]["next"])
            daten += seite["data"]
        return daten

    def anlegen(self, art, eigenschaften, bezuege):
        bezuege = {name: {"data": ziel} for name, ziel in bezuege.items()}
        daten = {"type": art, "attributes": eigenschaften, "relationships": bezuege}
        return self._anfrage("POST", f"{WURZEL}/v1/{art}", json={"data": daten})["data"]

    def aendern(self, art, kennung, eigenschaften):
        daten = {"type": art, "id": kennung, "attributes": eigenschaften}
        return self._anfrage("PATCH", f"{WURZEL}/v1/{art}/{kennung}", json={"data": daten})["data"]

    def loeschen(self, art, kennung):
        self._anfrage("DELETE", f"{WURZEL}/v1/{art}/{kennung}")

    @staticmethod
    def teile_senden(schritte, inhalt):
        """Die Dateiteile gehen an vorbereitete Adressen, ohne Anmeldung."""
        for schritt in schritte:
            teil = inhalt[schritt["offset"]:schritt["offset"] + schritt["length"]]
            kopf = {k["name"]: k["value"] for k in schritt["requestHeaders"]}
            antwort = requests.request(schritt["method"], schritt["url"], headers=kopf, data=teil, timeout=180)
            if not antwort.ok:
                raise AppleFehler(f"Dateiteil abgelehnt: {antwort.status_code}")
