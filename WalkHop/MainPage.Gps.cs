using System.Diagnostics;
using BruTile.Web;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling.Layers;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;
using NetTopologySuite.Geometries;

namespace WalkHop;

public partial class MainPage
{
    // ---- GPS ---------------------------------------------------------------
    private static void GpsLog(string msg) => Debug.WriteLine("[GPS] " + msg);

    private async Task GpsStart()
    {
        if (_gpsLaeuft) return;
        GpsLog("GpsStart");
#if IOS
        _gpsLaeuft = true;   // jeden Fix bringt die PositionsSchleife (Ortung, eigener Faden)
#else
        try
        {
            Geolocation.Default.LocationChanged -= AufPosition;
            Geolocation.Default.LocationChanged += AufPosition;
            // Medium statt Best: Best erzwingt faktisch GPS-only (drinnen lange kein Fix). Medium nutzt den
            // Fused-/Netzwerk-Standort mit und liefert auch in Gebäuden zügig eine Position.
            await Geolocation.Default.StartListeningForegroundAsync(
                new GeolocationListeningRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(1)));
            _gpsLaeuft = true;
        }
        catch (Exception ex) { Debug.WriteLine(ex); Status(L.T("st_gps_nicht_verfuegbar"), autoAus: true); }
#endif

        // WICHTIG: Foreground-Listening liefert auf Android wegen eines 50-m-Distanzfilters erst
        // NACH spürbarer Bewegung ein Update – im Stand (Testen!) käme nie eine Position, dann
        // bleibt _letztePos null → kein Beam, Kompass tut nichts, Navigation kann nicht starten.
        // Darum sofort die letzte bekannte Position zeigen und dann live nachführen.
        _ = ErstFixHolen();
        _ = PositionsSchleife();
        // Hinweis: Das app-weite Dauer-GPS (inkl. Hintergrund) läuft über DauerGps/HintergrundStandort,
        // gestartet beim App-Start – NICHT seitengebunden, damit es beim Seitenwechsel nicht abreißt.
    }

    /// <summary>Zeigt SOFORT die zuletzt bekannte Position an (instant, ohne auf einen frischen
    /// Fix zu warten) – damit Beam/Karte beim Start nicht leer bleiben.</summary>
    private async Task ErstFixHolen()
    {
        try
        {
            var letzte = await Ortung.LetzterAsync();
            GpsLog($"LastKnown = {(letzte == null ? "NULL" : "da")}");
            Meldung.Notiz("GPS", letzte == null ? "LastKnown = NULL"
                : $"LastKnown {letzte.Latitude:F5},{letzte.Longitude:F5} acc={letzte.Accuracy:0}m alter={(DateTimeOffset.UtcNow - letzte.Timestamp).TotalMinutes:0.0}min");
            if (letzte != null && _letztePos == null) VerarbeitePosition(letzte);
        }
        catch (Exception ex) { GpsLog("LastKnown-Fehler: " + ex.Message); }
    }

    /// <summary>Live-Positions-Schleife: fordert ununterbrochen den nächsten Fix an und verarbeitet
    /// ihn SOFORT, sobald er da ist – kein fester Sekundentakt. Umgeht den 50-m-Distanzfilter des
    /// Foreground-Listenings (der im Stand nie ein Update liefert). Die Taktung ergibt sich allein
    /// aus dem GPS (Consumer-GPS liefert physikalisch ~1 Fix/Sekunde).</summary>
    private async Task PositionsSchleife()
    {
        if (_positionsSchleifeLaeuft) return;
        _positionsSchleifeLaeuft = true;
        const int BackoffBasisMs = 1000;   // erste Wartezeit nach einem Fehlversuch
        const int BackoffMaxMs = 15000;    // gedeckelte Obergrenze (kein endloser Eng-Takt bei GPS-Ausfall)
        int fehler = 0;                    // Fehlerzähler fürs Backoff
        bool fehlerGemeldet = false;       // Nutzer-Feedback nur EINMAL je Fehlerserie (kein stiller Dauerfehler)
        try
        {
            while (_gpsLaeuft)
            {
                long start = Environment.TickCount64;
                bool ok = false;
                try
                {
                    // Medium (Fused-/Netzwerk-fähig) statt Best (GPS-only) → auch drinnen schnell ein Fix.
                    var loc = await Ortung.HolenAsync(TimeSpan.FromSeconds(10));
                    GpsLog($"Live-Fix = {(loc == null ? "NULL (Timeout)" : "da")}");
                    if (loc != null) { VerarbeitePosition(loc); ok = true; }
                }
                catch (Exception ex) { GpsLog("Live-Fehler: " + ex.Message); }

                if (ok)
                {
                    fehler = 0; fehlerGemeldet = false;   // Erfolg → Backoff + Feedback zurücksetzen
                    // Schutz gegen Leerlauf-Spin, falls GetLocationAsync sofort (ohne echten Fix) zurückkäme:
                    long dauer = Environment.TickCount64 - start;
                    if (dauer < 200) await Task.Delay(200 - (int)dauer);
                }
                else
                {
                    // Fehler / kein Fix (Timeout): Intervall gedeckelt exponentiell vergrößern, damit wir bei
                    // dauerhaftem GPS-Ausfall nicht im engen Takt weiterpollen (Akku/Log-Spam). Bei Erfolg → reset.
                    fehler++;
                    if (!fehlerGemeldet)
                    {
                        fehlerGemeldet = true;   // dezenter, einmaliger Hinweis statt stillem Dauerfehler
                        Meldung.Notiz("GPS", "Live-Fix Timeout/Fehler – kein Standort erhalten (drinnen? Ortung aus?)");
                        Hauptfaden.Tun(() =>
                        { if (_seiteLebt) Status(L.T("st_gps_nicht_verfuegbar"), autoAus: true); });
                    }
                    int warte = Math.Min(BackoffMaxMs, BackoffBasisMs * (1 << Math.Min(fehler - 1, 4)));
                    await Task.Delay(warte);
                }
            }
        }
        finally { _positionsSchleifeLaeuft = false; }
    }

    private void SensorenStoppen()
    {
        _gpsLaeuft = false;   // beendet die Live-Positions-Schleife (nur Anzeige; das app-weite Dauer-GPS läuft weiter)
        _tagesweg.Stopp();
#if !IOS
        try { Geolocation.Default.StopListeningForeground(); } catch (Exception ex) { Debug.WriteLine(ex); }
        Geolocation.Default.LocationChanged -= AufPosition;
#endif
        try { Ortung.Kompass.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
        Ortung.Kompass.ReadingChanged -= AufKompass;
        _kompassLaeuft = false;
        try { DeviceDisplay.Current.KeepScreenOn = false; } catch (Exception ex) { Debug.WriteLine(ex); }
    }

#if !IOS
    private void AufPosition(object? sender, GeolocationLocationChangedEventArgs e) => VerarbeitePosition(e.Location);
#endif

    /// <summary>Verarbeitet einen Standort – egal ob aus Foreground-Listening, Erst-Fix oder Poll.</summary>
    private void VerarbeitePosition(Microsoft.Maui.Devices.Sensors.Location loc)
    {
        // VERALTETEN Fix verwerfen: ein alter Cache-Standort (z. B. GetLastKnownLocation von gestern/
        // einem anderen Ort) darf NICHT als aktuelle Position / Routenstart dienen – sonst startet die
        // Route „ganz woanders" und die gewanderte Route zieht eine lange Linie dorthin. Nur verwerfen,
        // wenn der Zeitstempel PLAUSIBEL alt ist (10 min…2 Tage); absurde/fehlende Zeitstempel (Epoch/
        // Zukunft) NICHT verwerfen, sonst würgt ein Gerät mit schlechtem Zeitstempel das GPS ab.
        // 10 min (statt 2): ein wenige Minuten alter, ortsrichtiger LastKnown-Fix soll die Position weiter
        // seeden (drinnen/schwacher Empfang) – nur klar veraltete Fixes (anderer Ort) werden verworfen.
        var alter = DateTimeOffset.UtcNow - loc.Timestamp;
        bool verwerfen = alter > TimeSpan.FromMinutes(10) && alter < TimeSpan.FromDays(2);
        if (Environment.TickCount64 - _letztGpsLogMs > 3000)   // Diagnose ins Protokoll (gedrosselt)
        {
            _letztGpsLogMs = Environment.TickCount64;
            // mem = verwalteter Heap (steigt er über die Zeit stetig → Speicherleck als Crash-Ursache);
            // komp = Kompass hat Wert / Sensor läuft (bestätigt aus der Ferne, ob Bug „Karte dreht nicht" gefixt ist).
            long memMb = GC.GetTotalMemory(false) / (1024 * 1024);
            bool kompMon = false; try { kompMon = Ortung.Kompass.IsMonitoring; } catch (Exception ex) { Debug.WriteLine(ex); }
            Meldung.Notiz("GPS", $"Fix acc={loc.Accuracy:0}m alter={alter.TotalMinutes:0.0}min mem={memMb}MB komp={(_kompassHatWert ? "ja" : "nein")}/{(kompMon ? "an" : "aus")} → {(verwerfen ? "VERWORFEN" : "ok")}");
        }
        if (verwerfen) { GpsLog($"Fix verworfen (veraltet {alter.TotalMinutes:0} min)"); return; }
#if !IOS
        // Fortlaufend PERSISTENT speichern (Android/Windows). Auf iOS übernimmt das der app-weite
        // HintergrundStandort-Manager (speichert auch im Hintergrund) – hier NICHT nochmal (Doppelung).
        GpsVerteiler.Neu(loc.Latitude, loc.Longitude, loc.Accuracy ?? 0, loc.Timestamp);
#endif
        // Felder dürfen vom Worker-Thread gesetzt werden; UI/Karte nur auf dem UI-Thread.
        // Fahrtrichtung aus der BEWEGUNG berechnen (loc.Course ist auf vielen Geräten leer; N55 hat
        // keinen Kompass). Erst ab ~6 m → stabile Richtung, kein Zittern im Stand.
        if (_letzteKursGeo is { } prev)
        {
            if (NavGeo.Haversine(prev.lat, prev.lon, loc.Latitude, loc.Longitude) >= 6)
            {
                _gpsKurs = NavGeo.Bearing(prev.lat, prev.lon, loc.Latitude, loc.Longitude);
                _letzteKursGeo = (loc.Latitude, loc.Longitude);
            }
        }
        else _letzteKursGeo = (loc.Latitude, loc.Longitude);
        _letzteGeo = (loc.Latitude, loc.Longitude);
        GruppeLive.Sende(loc.Latitude, loc.Longitude);   // eigene Position in die Gruppe (gedrosselt, wenn aktiv)
        var (x, y) = ZuMercator(loc.Latitude, loc.Longitude);
        _letztePos = new MPoint(x, y);
        Hauptfaden.Tun(() =>
        {
            if (!_seiteLebt) return;   // Seite verlassen → keine Karten-/UI-Zugriffe mehr (fire-and-forget-Schutz)
            KompassSicherstellen();   // Kompass-Monitoring nach Seitenwechsel selbstheilend sicherstellen (iOS-Reihenfolge-Race)
            PositionZeichnen();
            double kurs = _kompassHatWert ? _heading : _gpsKurs;   // ohne Kompass-HW (N55): GPS-Fahrtrichtung
            // Route-VORSCHAU (Route liegt, aber Navigation noch nicht gestartet): die ganze Route bleibt
            // gefittet stehen – NICHT auf die Position folgen/zoomen/drehen (sonst rückt das Ziel aus dem Bild).
            bool inVorschau = _navPunkte != null && !_navAktiv;
            if (_zentrierenNaechsterFix && !inVorschau)
            {
                // Erster Fix (oder „Zentrieren" ohne vorherigen Fix): auf die Position zoomen und ausrichten.
                _zentrierenNaechsterFix = false;
                _map.Navigator.CenterOnAndZoomTo(_letztePos, Aufloesung(ZentrierZoom));
                if (_fahrtrichtung) _map.Navigator.RotateTo(-kurs);
            }
            else if (_folgen && KameraFrei && !inVorschau) _map.Navigator.CenterOn(_letztePos);
            // Kompass-Modus OHNE Kompass-Hardware: Karte in GPS-Fahrtrichtung drehen (greift nur bei Bewegung).
            if (_fahrtrichtung && !_kompassHatWert && KameraFrei && !inVorschau) _map.Navigator.RotateTo(-_gpsKurs);
            // Standort in der VORSCHAU deutlich korrigiert (z. B. GPS rekalibriert nach Kaltstart) → Route
            // NEU vom korrigierten Standort berechnen; sonst startet die Vorschau-Route weiter am falschen Punkt.
            if (inVorschau && _startUeberschreibung == null && _navStartGeo is { } sg && _navZiel is { } ziel
                && Environment.TickCount64 - _letztVorschauNeuMs > 5000
                && GpsFilter.VorschauNeuBerechnen(NavGeo.Haversine(sg.lat, sg.lon, loc.Latitude, loc.Longitude)))
            {
                _letztVorschauNeuMs = Environment.TickCount64;
                Meldung.Notiz("NAV", "Standort in Vorschau korrigiert → Route neu berechnen");
                _ = RouteZu(ziel.lat, ziel.lon, folge: true);
            }
            if (_navPunkte != null) AktualisiereNav(loc.Latitude, loc.Longitude);
        });
    }

    // ---- Kompass -----------------------------------------------------------
    private void KompassStart()
    {
        if (_kompassLaeuft) return;
        try
        {
            Ortung.Kompass.ReadingChanged -= AufKompass;
            Ortung.Kompass.ReadingChanged += AufKompass;
            if (!Ortung.Kompass.IsMonitoring) Ortung.Kompass.Start(SensorSpeed.UI);
            _kompassLaeuft = true;
        }
        catch (FeatureNotSupportedException) { _kompassMoeglich = false; Meldung.Notiz("KOMPASS", "Gerät hat keinen Kompass-Sensor"); }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>Stellt bei JEDEM Fix sicher, dass das Kompass-Monitoring läuft – selbstheilend.
    /// Grund: <see cref="Compass"/>.Default ist ein prozessweiter Singleton. Beim Seitenwechsel
    /// Übersicht → Navigation erscheint auf iOS die neue Seite VOR dem OnDisappearing der alten;
    /// die Übersichtsseite stoppt den Kompass dann NACHDEM diese Seite ihn gestartet hat. Ergebnis:
    /// unser Handler ist zwar abonniert, aber das Monitoring ist aus → keine Kompass-Ereignisse, die
    /// Karte dreht nicht mit und der Blickrichtungs-Beam bleibt starr (zeigt „immer nach oben").
    /// Der <see cref="_kompassLaeuft"/>-Guard in <see cref="KompassStart"/> verhindert das Neustarten –
    /// darum hier direkt am echten Monitoring-Zustand ansetzen (billig: meist nur ein IsMonitoring-Check).</summary>
    private void KompassSicherstellen()
    {
        if (!_seiteLebt || !_kompassMoeglich) return;
        try
        {
            if (Ortung.Kompass.IsMonitoring) return;   // läuft bereits → Normalfall, nichts tun
            Ortung.Kompass.ReadingChanged -= AufKompass;
            Ortung.Kompass.ReadingChanged += AufKompass;
            Ortung.Kompass.Start(SensorSpeed.UI);
            _kompassLaeuft = true;
            Meldung.Notiz("KOMPASS", "Monitoring war aus → neu gestartet");
        }
        catch (FeatureNotSupportedException) { _kompassMoeglich = false; Meldung.Notiz("KOMPASS", "Gerät hat keinen Kompass-Sensor"); }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    private void AufKompass(object? sender, CompassChangedEventArgs e)
    {
        _heading = e.Reading.HeadingMagneticNorth;
        _kompassHatWert = true;
        Hauptfaden.Tun(() =>
        {
            // Chevron nur bei spürbarer Kurs-Änderung neu zeichnen (Redraw drosseln).
            if (KarteHelfer.Winkeldifferenz(_heading, _gezeichnetHeading) > 3)
            { _gezeichnetHeading = _heading; PositionZeichnen(); }
            // RotateTo NUR bei spürbarer Kurs-Änderung (>1,5°): sonst dreht jeder Sensor-Tick (~16 Hz) die
            // Karte und löst einen Voll-Redraw aus (Akku/Jitter). Nicht während Touch / nicht in der Vorschau.
            if (_fahrtrichtung && KameraFrei && !(_navPunkte != null && !_navAktiv)
                && KarteHelfer.Winkeldifferenz(_heading, _gedrehtHeading) > 1.5)
            { _gedrehtHeading = _heading; _map.Navigator.RotateTo(-_heading); }
        });
    }

    // Standortanzeige im Google-Maps-Stil: Standortpunkt + glatter Blickrichtungs-Beam (gerenderte
    // Bitmap mit Alpha-Verlauf). Bildschirm-konstant (kein Zoom-Redraw), dreht mit Kompass/GPS-Kurs.
    // Beam-Grafik + Zeichenlogik liegen gemeinsam mit der Übersichtskarte in KarteHelfer.
    private void PositionZeichnen()
    {
        var pos = (_letztePos != null && _letzteGeo != null) ? _letztePos : null;
        double kursGrad = _kompassHatWert ? _heading : _gpsKurs;   // Blickrichtung in Grad
        KarteHelfer.PositionBeamZeichnen(_positionLayer, pos, kursGrad);
    }
}
