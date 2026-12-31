# WalkHop — App (.NET 10 MAUI)

Native App für Android, iOS und Windows zum Wandern: Touren entdecken, Karte, Abbiege-Navigation, GPS und Kompass,
Offline-Karten, Standort der Gruppe live. Server ist Django unter `AppConfig.ApiBase` (`https://spin1more.com`;
`/navi/*` Routing, `/ausfluege/*` Touren und Geocode, `/api/*` Konto). Ausführliche Fassung:
`Doc/regeln/CLAUDE-vollfassung.md`.

> **`README.md` ist veraltet** — es beschreibt eine frühere WebView-Hülle. Die App ist komplett nativ (Mapsui, eigene
> Navigation in C#). Den WebView gibt es nur noch als Selbsttest im Debug-Build (`TestPage`).

Mehrere Marken: `AppConfig.Marke` und `ApplicationTitle` setzen den Namen (Vorgabe „WalkHop“). **App-ID nie ändern:**
Android und Windows `com.walkhop.app` (csproj), iOS `walkhop` (GitHub-Variable `IOS_BUNDLE_ID`, überschreibt die csproj;
daran hängen App Store Connect, Profil und TestFlight).

## Ordner
`WalkHop/` die App · `WalkHop.Tests/` xUnit-Logiktests ohne MAUI · `WalkHop.UITests/` Appium, nur mit Emulator ·
`tests/` JS-Testfälle für den Debug-Selbsttest · `tools/` Emulator-Einrichtung · `sign/` iOS-Signierung ·
`.github/workflows/ios.yml` iOS-Build, `store-bilder.yml` App-Store-Bilder im Simulator, `store-bilder-hochladen.yml` legt sie in den Store-Eintrag. Die beiden ersten suchen bis zu zehnmal einen freien Mac, ihre Schritte stehen in `ios-mac.yml` und `store-bilder-mac.yml` (`tools/store_bilder/`, Befehl `/storebilder`). Eigenes Git-Repo, **keine `.sln`** — je Projekt bauen.

## Bauen und Testen (nur auf Ansage, siehe `../CLAUDE.md`)
```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1
dotnet build WalkHop/WalkHop.csproj -f net10.0-windows10.0.19041.0     # schnellster Kompilier-Check
dotnet build WalkHop/WalkHop.csproj -f net10.0-android -t:Run          # auf Emulator/Gerät starten
dotnet test WalkHop.Tests/WalkHop.Tests.csproj [--filter "FullyQualifiedName~GeocodeDetailTests"]
```
- **iOS baut nicht unter Windows**, nur über `ios.yml` (von Hand gestartet → signiert → TestFlight). Build-Nummer =
  `github.run_number`, Anzeigeversion = `ApplicationDisplayVersion` (soll der Server-`VERSION` entsprechen). Apple-Team
  `E7F22WZ26P`. Verlangt das SDK ein neueres Xcode, `XCODE_VERSION` in `ios-mac.yml` und `store-bilder-mac.yml` anheben.
- `WalkHop.UITests` braucht Emulator, laufenden Appium-Server und vorher erteilte Standort-Erlaubnis. Genau ein
  App-Neustart je Fixture (`[OneTimeSetUp]`). `AutomationId` wird zur Android-`resource-id`
  (`com.walkhop.app:id/<id>`), angesprochen über `ResId(...)`.

## Aufbau
- **Große Seiten sind `partial class`-es über mehrere Dateien** (je ~200–300 Zeilen) — immer alle Teile ansehen:
  - `MainPage` = Navigation: `.xaml.cs` (Felder, Lebenszyklus, Karte), `.Gps.cs` (Positionsschleife, Kompass),
    `.Navigation.cs` (Route, Manöver, Ansagen, Neuberechnung), `.Karte.cs`, `.Vorschlaege.cs`, `.Gruppe.cs`.
  - `UebersichtPage` = Startkarte (Touren, Umkreis, Filter, Suche): `.Karte.cs`, `.Touren.cs`, `.Dialog.cs`, `.Foto.cs`,
    `.Gruppe.cs`.
  - `EinstellungenPage` = Reiter Allgemein/Navigation/Karte/Gruppe/Konto/Benutzeroberfläche, gemalt aus `Border`+`Label`
    (`TabWechseln(...)`).
- Navigation über `AppShell` (`Shell.Current.GoToAsync("//navigation")`). Sensoren und Abfragen starten und stoppen in
  `OnAppearing`/`OnDisappearing`.
- **Zwei Mapsui-Karten** teilen das Zeichnen in `Services/KarteHelfer.cs`:
  - Die Live-Position kommt aus einer Schleife mit `Geolocation.GetLocationAsync(Medium)` (ohne 50-m-Filter).
  - `_folgen` zentriert je GPS-Fix; **eine Zoom- oder Schwenkgeste schaltet `_folgen` aus**, `KameraFrei` verhindert
    Sprünge während einer Berührung.
  - **Der Kompass ist prozessweit einer** (`Compass.Default`); unter iOS kann die verlassene Seite ihn stoppen —
    `KompassSicherstellen()` startet ihn bei jedem Fix neu. Ohne Kompass dreht die Karte nach dem GPS-Kurs.
- **`Services/` enthält Netz, Parsing und Logik, möglichst ohne MAUI.** `Meldung.cs` ist ganz MAUI-frei, damit das
  Testprojekt Service-Dateien direkt einbinden kann. Wichtig: `RouteService`, `NaviLogik`, `NavGeo`, `TourService`,
  `GeocodeService`, `GruppeLive`/`GruppeService`, `OfflineKarte`/`OfflineManager`, `Protokoll`, `GpsSpeicher`/`DauerGps`,
  `Auth`, `MapQuellen`.
- **Live-Gruppe:** `GruppeLive` (statisch) hält Code und Namen (`Einst.GruppenCode`), fragt die Mitglieder ab und sendet
  die eigene Position gedrosselt. Bedienung unter Einstellungen → „Gruppe“. Deep-Link `walkhop://g/<code>` →
  `DeepLink.cs`. (`MainPage.Gruppe.cs` fragt noch selbst ab.)
- **Standort, Standort-Erlaubnis und Kompass nur über `Services/Ortung.cs`,** nie über MAUIs `Geolocation`, `Compass` oder
  `Permissions.LocationWhenInUse`: Auf iOS blockieren die den Hauptfaden, dann beendet iOS die App. CoreLocation läuft
  dort nur auf `Platforms/iOS/StandortFaden.cs`.
- **iOS-Hintergrund-GPS:** MAUI setzt `AllowsBackgroundLocationUpdates` nicht. Darum `UIBackgroundModes=location` und
  ein eigener `CLLocationManager` (`Platforms/iOS/HintergrundStandort.cs`), gestartet über `DauerGps` — sonst bricht die
  Navigation im Hintergrund ab.
- Texte: `Lokalisierung/Texte.cs` (de/en), die 15 weiteren Sprachen (Liste: `Sprachen.cs`) in `Lokalisierung/Sprachen/`, im XAML `{loc:Translate key}`, im Code `L.T("key", …)`.
- `Einst.cs` speichert die Einstellungen. `Protokoll.cs` schreibt ein Diagnoseprotokoll, fängt unbehandelte Fehler und
  schickt sie an den Server (`/opt/walkhop/logs/applogs/`).
- `HaengerWache.cs` meldet Hänger ab 3 s sofort (`[STILLSTAND]`), `Bedienung.cs` schreibt Seiten und Berührungen mit
  (`[BEDIENUNG]`): nur Kennungen und Knopftexte, nie Eingaben oder Gruppen-Codes.

## Fallen
- **`WalkHop.Tests.csproj` bindet Service-Dateien einzeln ein** (`<Compile Include="..\WalkHop\Services\X.cs" />`). Einen
  neuen Service testen = dort eintragen; er muss MAUI-frei bleiben.
- `WalkHop.csproj` nimmt alle `.cs`/`.xaml` automatisch; nur `TestPage` und `SpinWebChromeClient` sind im Release
  ausgeschlossen.
- `ApplicationVersion` (Build-Nummer) nie von Hand erhöhen — die CI setzt sie.
- Ein entferntes `x:Name` im XAML bricht alle Verweise im Code — beim Umbau XAML und alle Teildateien mitziehen.
