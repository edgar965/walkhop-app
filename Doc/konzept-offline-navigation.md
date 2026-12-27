# Konzept: Navigation ohne Internet

Stand 27.12.2026. Noch nichts davon ist gebaut.

## Ziel
Wer eine Region herunterlädt, bekommt nicht nur das Kartenbild, sondern kann dort ohne Internet Routen berechnen
(Auto, Rad, zu Fuß), bei Abweichung neu berechnen und Orte suchen. Außerhalb der geladenen Regionen zeigt eine grobe
Europakarte, wo man ist.

## Ist-Zustand
- Offline gibt es nur Kartenbilder. Route, Neuberechnung und Ortssuche fragen den Server.
- Der Server rechnet Brandenburg/Berlin mit der eigenen Valhalla-Instanz. Alles andere geht seit heute an den
  öffentlichen Valhalla von FOSSGIS.
- Eine Übersichtskarte fehlt. Regionen werden ab Zoomstufe 10 geladen; gröbere Stufen sind offline nur da, wenn man sie
  vorher online angesehen hat.

## Wege zur Offline-Route

| Weg | Dafür | Dagegen |
|---|---|---|
| **A. Valhalla in der App** (`valhalla-mobile`, MIT, iOS und Android) | derselbe Rechner wie auf dem Server, gleiches Anfrage- und Antwortformat, auch Touren-Abgleich (`trace_route`), aktiv gepflegt (0.6.6 vom 16.11.2026) | native Bibliothek muss an .NET angebunden werden; iOS mindestens 16.4 statt heute 15.0 |
| B. Itinero (reines C#) | keine native Bibliothek | letzter Stand im Repo Februar 2024, 1.6 nur als Vorabversion; Abbiegeanweisungen müssten wir angleichen |
| C. Eigener Routenrechner in C# | volle Kontrolle, klein | Abbiegeverbote, Einbahnstraßen und Ansagetexte alles selbst; für Autos der riskanteste Weg |
| D. Nur geplante Routen speichern | wenig Aufwand | keine neue Route und keine Neuberechnung im Funkloch |

**Empfehlung: A.** Auf iOS bietet die Bibliothek eine kleine Objective-C-Klasse: Konfiguration laden, dann `route` und
`traceRoute` mit JSON als Text. Der vorhandene Parser in `RouteService` sollte damit weiter passen.

## Aufbau

### 1. Datenpaket je Region
- Inhalt: Straßennetz als Valhalla-Kacheln (`.tar`) und eine Ortsliste (Name, Art, Koordinaten) aus OpenStreetMap.
- Größe: Brandenburg hat 362 MB Netz bei 283 MB OSM-Daten. Die ganzen Kanaren haben 61 MB OSM-Daten, nach demselben
  Verhältnis also etwa 78 MB Netz. Lanzarote allein ist kleiner; die genaue Größe zeigt erst der Bau.
- Bau auf dem Arbeitsrechner, nicht auf dem Server (4 GB RAM, zwei Kerne). Der Server liefert nur die fertige Datei aus.
- `karten.json` nennt je Region zusätzlich Adresse, Größe, Prüfsumme und Fassung. Die Fassung muss zur Bibliothek in der
  App passen, sonst wird das Paket nicht benutzt.

### 2. App
- „Region laden“ holt Karte, Netz und Ortsliste in einem Durchgang; „Meine Offline-Karten“ zeigt und löscht sie.
- `RouteService` bekommt zwei Quellen mit gleicher Schnittstelle: Server und Gerät. Liegen Start und Ziel in einer
  geladenen Region, rechnet das Gerät, sonst der Server.
- Neuberechnung nutzt denselben Weg und funktioniert damit im Funkloch.
- Die Optionen (Autobahn meiden, Wegtyp) verschachtelt heute der Server; das muss die App für das Gerät selbst tun.
- Die Ortssuche fragt offline die Ortsliste ab. Hausnummern sind in der ersten Fassung nicht dabei.

### 3. Grobe Europakarte
- Kachelbilder bis Stufe 7 wären 924 Stück. Vier Stichproben bei OpenTopoMap hatten je 38 bis 48 KB, zusammen also rund
  40 MB. Für viele Nutzer wäre das ein Massen-Download bei einem fremden Dienst.
- **Empfehlung:** Küsten, Grenzen, große Straßen und Städte aus Natural Earth (gemeinfrei) fest in die App legen und
  unter den Kartenbildern zeichnen. Das kostet keinen Download, bleibt in jeder Zoomstufe scharf und ist immer da.

## Reihenfolge

| Schritt | Ergebnis | Fertig, wenn |
|---|---|---|
| 1. Europakarte | man sieht überall, wo man ist | Flugmodus, frische Installation: Umrisse und Position sichtbar |
| 2. Machbarkeit | Valhalla läuft in einer Test-App | Lanzarote-Route im iOS-Simulator ohne Netz, gleich wie auf dem Server |
| 3. Datenpaket | Lanzarote auf dem Server | Größe und Prüfsumme stimmen, 20 Testrouten wie beim öffentlichen Valhalla |
| 4. Einbau iOS | Route und Neuberechnung im Flugmodus | auf dem iPhone gefahren und gegangen |
| 5. Ortssuche, Android, weitere Regionen | vollständige Funktion | dieselben Prüfungen je Region |

Schritt 2 entscheidet: Klappt die Anbindung an .NET nicht, bleibt B oder D.

## Risiken
- **App-Größe:** Die iOS-Bibliothek ist gepackt 22 MB groß. Wie viel davon in der App ankommt, zeigt Schritt 2.
- **Alter der Daten:** Neue Sperrungen und Straßen fehlen, bis das Paket neu gebaut ist. Vorschlag: vierteljährlich.
- **Verkehrslage:** Staus kennt die Navigation weder online noch offline.
- **Lizenz:** OpenStreetMap-Daten dürfen offline genutzt werden, die Quelle muss in der App genannt sein.

## Zu entscheiden
1. Darf die App künftig iOS 16.4 verlangen? Empfehlung: ja.
2. Zählen Offline-Routen auf das Tageskontingent? Empfehlung: nein, das Offline-Paket ist die Bezahlleistung.
3. Mit welcher Region anfangen? Empfehlung: Lanzarote, danach Berlin/Brandenburg.
