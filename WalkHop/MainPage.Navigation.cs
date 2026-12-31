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
    private async Task TourStarten(TourInfo tour)
    {
        _folgen = false;
        if (tour.Route.Count < 2)   // Start-only-Tour: einfach dorthin navigieren
        {
            if (tour.Start is { } st) await RouteZu(st.lat, st.lon);
            return;
        }
        Status(L.T("st_tour_vorbereiten"));
        // Echte Abbiege-Manöver entlang der GPX-Route per Map-Matching (trace.json).
        string costing = tour.Facetten.Contains("radtour") ? "bicycle" : "pedestrian";
        RouteErgebnis? erg = null;
        try { erg = await RouteService.TraceAsync(tour.Route, costing, Einst.NaviLocale); }
        catch (Exception ex) { Debug.WriteLine(ex); }
        var punkte = erg != null && erg.Punkte.Count >= 2 ? erg.Punkte : tour.Route;
        var man = erg?.Manoever ?? new List<Manoever>();
        _istTour = true; _tourOriginal = _tourGanz = punkte; _navZiel = punkte[^1]; _anfrageStart = null; _zielName = null;
        double dauer = erg != null && erg.Minuten > 0 ? erg.Minuten : tour.DauerMin;
        _navMinuten = dauer;
        var ank = DateTime.Now.AddMinutes(dauer).ToString("HH:mm");
        _alternativen.Clear();
        NavStart(punkte, man, $"{tour.Name} · {FmtKmVon(tour.Km)}", ank);
        Status(null);
        NaviAktivieren();   // aus dem Tour-Dialog gestartet → sofort aktiv (keine Vorschau mit „Start")
    }

    /// <summary>Plant die Route und zeigt sie als Vorschau; false = keine neue Route, die alte Anzeige bleibt.
    /// <paramref name="folge"/>: von der App selbst ausgelöst → zählt nicht als neue Route.</summary>
    private async Task<bool> RouteZu(double zielLat, double zielLon, string? zielName = null, bool folge = false)
    {
        var start = _startUeberschreibung ?? _letzteGeo;
        if (start == null)   // kurz auf den ersten GPS-Fix warten (Race beim Seitenwechsel/Kaltstart)
        {
            Status(L.T("st_warte_gps"));
            for (int i = 0; i < 24 && _letzteGeo == null; i++) await Task.Delay(250);
            start = _startUeberschreibung ?? _letzteGeo;
        }
        bool standardStart = false;
        if (start == null)
        {
            // Kein GPS (z. B. drinnen) → statt Abbruch vom Ersatz-Standort (Einstellungen → Karte, Vorgabe
            // Brandenburger Tor) aus routen, damit man die Navigation auch ohne Empfang planen/ausprobieren kann.
            start = (Einst.StandardLat, Einst.StandardLng);
            standardStart = true;
        }
        // Nur eine GPS-basierte Vorschau darf sich bei Standort-Korrektur selbst neu berechnen
        // (nicht bei „von hier" oder Standard-Punkt – die sind bewusst gesetzt).
        bool gpsStart = _startUeberschreibung == null && !standardStart;
        Meldung.Notiz("NAV", $"RouteZu Luftlinie={NavGeo.Haversine(start.Value.lat, start.Value.lon, zielLat, zielLon):0}m override={_startUeberschreibung != null} standard={standardStart}");
        Status(standardStart
            ? L.T("st_start_standardpunkt", Standort.StandardnameAnzeige(Einst.StandardName))
            : L.T("st_route_berechnet"));
        try
        {
            // EINE Anfrage mit echten Routen-Alternativen (alternates=2). Costing-Varianten (Offroad-%)
            // liefern in der Praxis fast immer dieselbe Route – die Router-Alternativen sind topologisch
            // verschieden → „Empfohlen" (blau) + bis zu 2 Alternativen (violett/orange).
            var opt = RouteService.CostingOptionen(Einst.Profil, Einst.Wegtyp,
                Einst.VermeideAutobahn, Einst.VermeideUnbefestigt, Einst.VermeideSchlechteOberflaeche,
                Einst.OffroadProzent);
            var (haupt, alternativen) = await RouteService.RouteVollAsync(start.Value.lat, start.Value.lon,
                zielLat, zielLon, Einst.Profil, opt, Einst.NaviLocale, 2, folge);
            if (haupt == null || haupt.Punkte.Count < 2) { Status(L.T("st_keine_route"), autoAus: true); return false; }
            _startUeberschreibung = null;
            if (_navZiel != (zielLat, zielLon)) _zielName = null;   // beim Umrouten bleibt der Name stehen
            _istTour = false; _tourOriginal = _tourGanz = null; _navZiel = (zielLat, zielLon);
            _anfrageStart = start;
            _navStartGeo = gpsStart ? start : null;   // Basis für die Vorschau-Neuberechnung bei GPS-Korrektur
            _alternativen = new();          // Vorschläge ersetzen die früheren (grauen) Alternativen
            _vorschlaege = VorschlaegeAusRoute(haupt, alternativen);
            Meldung.Notiz("NAV", $"Vorschläge: {_vorschlaege.Count} (Haupt {haupt.Km:0.0} km, {alternativen.Count} Alternativen)");
            VorschlagWaehlen(0, fit: true);  // „Empfohlen" als Vorschau aktivieren
            Status(null);
            _ = ZielMerkenMitName(zielLat, zielLon, zielName);   // Name ggf. per Reverse-Geocoding (Hintergrund)
            _ = Auth.AktualisiereAsync();   // Tageszähler im Konto aktualisieren
            return true;
        }
        catch (PaywallException) { await TageslimitZeigen("tageslimit_routen"); }
        catch (Exception ex) { Debug.WriteLine(ex); Status(L.T("st_routing_nicht_erreichbar"), autoAus: true); }
        return false;
    }

    // Ohne Kaufhinweis: siehe KontoBereich.
    private async Task TageslimitZeigen(string schluessel)
    {
        Status(null);
        await DisplayAlertAsync(L.T("tageslimit_titel"), L.T(schluessel), L.T("ok"));
    }

    // ---- gemeinsame Navigations-/Routen-Anzeige ----------------------------
    private void NavStart(List<(double lat, double lon)> punkte, List<Manoever> manoever, string infoText, string ankunft = "", bool fitKamera = true, bool imLauf = false, bool vorschlagModus = false)
    {
        if (punkte == null || punkte.Count < 2) { Status(L.T("st_route_ungueltig"), autoAus: true); return; }
        Meldung.Notiz("NAV", $"NavStart: {punkte.Count} Pkt, imLauf={imLauf}, vorschlag={vorschlagModus}, warAktiv={_navAktiv}");
        // Diagnose „Navigation bricht ab": eine Route OHNE imLauf zu setzen, während aktiv navigiert wird,
        // würde in die „Start"-Vorschau zurückfallen. Sollte nicht (mehr) vorkommen → sonst hier sichtbar.
        if (!imLauf && _navAktiv) Meldung.Notiz("NAV", "!! Route ohne imLauf gesetzt trotz aktiver Navigation → Vorschau");
        // Frisch berechnete Route → Vorschau (Start-Knopf). Ein Reroute WÄHREND der aktiven Navigation
        // (imLauf) darf NICHT in die Vorschau zurückwerfen – sonst poppt der „Start"-Knopf auf, die
        // Turn-by-Turn-Führung stoppt und es wird nicht mehr automatisch neu geroutet. Dann bleibt
        // _navAktiv==true und die Route wird nur ausgetauscht (mit frischer Reroute-Schonfrist).
        if (!imLauf)
        {
            _navAktiv = false;
            // Der Pfeil der bisherigen Navigation muss mit weg: In der Vorschau zeichnet ihn beim Zoomen
            // niemand mehr nach, er bliebe in alter Größe liegen und wüchse mit der Karte (30.12.2026).
            RichtungAus();
        }
        else _navStartMs = Environment.TickCount64;
        // vorschlagModus: mehrere farbige Varianten zeichnen (gewählte hervorgehoben). Jeder ANDERE Flow
        // (Tour, Plan, Umkehr, Reroute …) verwirft alte Vorschläge und zeichnet die eine Route normal.
        if (vorschlagModus) VorschlaegeZeichnen(fitKamera);
        else { VorschlaegeVerwerfen(); ZeichneRoute(punkte, fitKamera); }
        _navPunkte = punkte;
        _navKum = NavGeo.Kumulativ(punkte);
        AnmarschBeginnen(punkte);
        manoever = ZielBeginnen(punkte, manoever);
        _navManoever = manoever;
        _navManoeverBegin = manoever.Select(m => m.BeginIndex).ToArray();   // 1× vorberechnet für NaviLogik.NaechstesManoever
        _navGesamt = _navKum[^1];
        _ankunftText = ankunft;
        _letztGesprochen = -1;
        _vorabGesprochen = -1;
        _tonManoever = -1;
        _navIdx = 0;
        _weg.Neu();
        _zielAngesagt = false;
        _pfeilEntlangGezeichnet = -1;   // neue Route-Geometrie → Richtungspfeil beim nächsten Fix neu bauen (nicht am alten Verlauf hängen)
        NaviPanel.IsVisible = true;
        RichtungBtn.IsVisible = true;   // „Richtung umkehren" verfügbar, sobald eine Route/Tour liegt (Vorschau wie Lauf)
        _ = HoeheLaden(punkte);   // Höhenprofil der (gewählten) Route IMMER laden – sonst steht beim Vorschlag-Wechsel ein falsches Profil
        DistNaechstLabel.Text = "";
        NaviInfoLabel.Text = infoText;
        _zielInfo = infoText;
        ZielZeileSetzen();
        double ohneWeg = Zielweg.Zaehlt(_zielweg.Luecke);
        VorschauSummary.Text = $"{FmtZeit(_navMinuten + Zielweg.Minuten(ohneWeg))} · {FmtKm(_navGesamt + ohneWeg)}";   // Vorschau-Zusammenfassung
        TabsMarkieren();
        NaviZustandAnzeigen();
        AltAnzeigen();
        // Vorschau EINGEKLAPPT (Peek) zeigen, NICHT aufpoppen: der „Start"-Knopf sitzt jetzt klein
        // in der Peek-Zeile neben den Transport-Icons, daher muss die Schublade nicht aufklappen –
        // so bleibt die ganze (oben kamera-gefittete) Route sichtbar und zentriert.
        if (!_navAktiv) SheetSetzen(false, animiert: false);
        if (_navAktiv && _letzteGeo != null) AktualisiereNav(_letzteGeo.Value.lat, _letzteGeo.Value.lon);
    }

    // ---- Vorschau ⇄ Lauf (maps.me-Stil) ----
    private bool _navAktiv;
    private long _navStartMs;   // Start-/Reroute-Zeitpunkt → kurze Reroute-Schonfrist (s. AktualisiereNav)

    private void NaviZustandAnzeigen()
    {
        NaviVorschau.IsVisible = !_navAktiv;
        NaviLaufKopf.IsVisible = _navAktiv;
        StartBtn.IsVisible = !_navAktiv;     // kleiner Start in der Transport-Zeile (Peek)
        StopBtnPeek.IsVisible = _navAktiv;   // einziger Stop, im immer sichtbaren Peek
        ZurueckBtn.IsVisible = !_navAktiv;   // „Zurück" zur Start-Seite nur in der Vorschau (vor Start / nach Stop)
        AnweisungBox.IsVisible = _navAktiv;
        // In der Vorschau mittig; unterwegs steht links das grüne Feld, dann rückt „Richtung" neben die Kartenknöpfe.
        RichtungBtn.HorizontalOptions = _navAktiv ? LayoutOptions.End : LayoutOptions.Center;
        RichtungBtn.Margin = new Thickness(0, 10, _navAktiv ? 64 : 0, 0);
        TourAktionen.IsVisible = _istTour;   // Tour-Aktionen nur bei aktiver Tour (im Navi-Panel)
        if (_navAktiv) AltChip.IsVisible = false;   // nach Start keine graue Alternativ-Anzeige
    }

    private void TabsMarkieren()
    {
        TabAuto.StrokeThickness = TabFuss.StrokeThickness = TabRad.StrokeThickness = 0;
        var sel = Einst.Profil switch { "auto" => TabAuto, "bicycle" => TabRad, _ => TabFuss };
        sel.StrokeThickness = 2;
    }

    // Start-Knopf: Vorschau → aktive Navigation.
    private void OnStartNavigation(object? sender, EventArgs e) => NaviAktivieren();

    // Aktive Navigation einschalten (Start-Knopf der Vorschau ODER direkt beim Start aus dem
    // Tour-Detail-Dialog – dort soll ja keine Vorschau mit „Start" mehr kommen, die Navigation
    // läuft sofort und zeigt den Lauf-Kopf mit Stop).
    private void NaviAktivieren()
    {
        if (_navPunkte == null || _navPunkte.Count < 2) return;
        if (SchonAmZiel())
        {
            // Z. B. nach „Richtung" am alten Startpunkt: Sonst wäre die Fahrt im selben Moment zu Ende und die Route weg.
            Status(L.T("st_schon_am_ziel"), autoAus: true);
            return;
        }
        _navAktiv = true;
        Meldung.Notiz("NAV", $"Navigation aktiviert (Start), {_navPunkte.Count} Pkt");
        // Ab Start nur noch die gewählte Route (normal blau) zeigen – die anderen Vorschläge verwerfen.
        // (Höhenprofil wurde bereits in NavStart geladen → kein erneuter Request nötig.)
        if (_vorschlaege.Count > 0) { VorschlaegeVerwerfen(); ZeichneRoute(_navPunkte, fitKamera: false); }
        _navStartMs = Environment.TickCount64;   // Schonfrist: direkt nach Start/Reroute nicht sofort wieder umrouten
        _zentrierenNaechsterFix = false;   // beim Start die per fitKamera gefittete GANZE Route NICHT durch
                                           // Auto-Zoom auf die Position überschreiben (sonst nur ein Bruchteil sichtbar);
                                           // der Nutzer kann mit „Zentrieren" jederzeit auf seine Position springen.
        _letztNotifText = "";
        _tonManoever = -1;
        _ = NaviNotif.BerechtigungAsync();   // Notification-Berechtigung fürs Watch-Spiegeln
        NaviZustandAnzeigen();
        SheetSetzen(false);   // Schublade auf kompakten Peek einklappen
        try { DeviceDisplay.Current.KeepScreenOn = Einst.BildschirmWach; } catch (Exception ex) { Debug.WriteLine(ex); }
        if (_letzteGeo != null) AktualisiereNav(_letzteGeo.Value.lat, _letzteGeo.Value.lon);
    }

    // Transport-Tab in der Vorschau: Modus wechseln + Route neu berechnen.
    private async void OnVorschauProfil(object? sender, TappedEventArgs e)
    {
        var profil = e.Parameter as string ?? "pedestrian";
        var vorher = Einst.Profil;
        if (profil == vorher) return;
        Einst.Profil = profil;
        TabsMarkieren();
        if (_istTour && _tourOriginal != null) await NavStartGetracet(_tourOriginal, NaviInfoLabel.Text, _ankunftText, fit: false);
        else if (_navZiel is { } z && !await RouteZu(z.lat, z.lon) && Einst.Profil == profil)
        {
            Einst.Profil = vorher;   // die alte Route steht noch da → ihr Verkehrsmittel muss markiert bleiben
            TabsMarkieren();
        }
    }

    // Rundwege nicht: Dort steht man am Start immer auch am Ziel.
    private bool SchonAmZiel()
    {
        if (_letzteGeo is not { } geo || _navPunkte == null || _navKum == null) return false;
        if (NaviLogik.IstRundweg(_navPunkte, _navGesamt)) return false;
        var (_, entlang, abstand) = NavGeo.Projektion(geo.lat, geo.lon, _navPunkte, _navKum);
        return AmZiel(geo.lat, geo.lon, NaviLogik.Reststrecke(_navGesamt, entlang), abstand);
    }

    private bool AmZiel(double lat, double lon, double rest, double abstand)
    {
        double direkt = LuftlinieZumZiel(lat, lon);
        if (_zielweg.Weiter) return direkt < ZielRadiusMeter;   // die Route endet vor dem Ziel
        return NaviLogik.ZielErreicht(rest, abstand, direkt, ZielRadiusMeter, RerouteSchwelleMeter);
    }

    private void AktualisiereNav(double lat, double lon)
    {
        if (!_navAktiv || _navPunkte == null || _navKum == null) return;   // in der Vorschau noch keine Turn-by-Turn-Updates
        // Am Start eines Rundwegs liegt auch das Ende: Bis zum Losgehen zählt dort der Anfang.
        bool rundweg = NaviLogik.IstRundweg(_navPunkte, _navGesamt);
        bool amStart = rundweg && !_weg.Losgegangen
            && NavGeo.Haversine(lat, lon, _navPunkte[0].lat, _navPunkte[0].lon) < RerouteSchwelleMeter;
        var (idx, entlang, abstand) = NavGeo.Projektion(lat, lon, _navPunkte, _navKum, amStart ? 0 : _navIdx);
        _navIdx = idx;   // Fenster-Hinweis für den nächsten Tick (O(1) statt O(n))
        _weg.Melden(entlang);
        double rest = NaviLogik.Reststrecke(_navGesamt, entlang);
        double direkt = LuftlinieZumZiel(lat, lon);
        ZielwegPruefen(lat, lon, rest, abstand, direkt);
        RichtungPfeilAktualisieren(entlang);   // Richtungspfeil (Routenfarbe) voraus mitführen

        // Auto-Reroute bei Abweichung von der Route (>50 m), gedrosselt. Schonfrist nach Start/Reroute
        // (10 s): verhindert den spurious Sofort-Reroute am (Rundtour-)Start, der die volle Tour durch
        // ein Fragment ersetzt + zurück in die „Start"-Vorschau springt, bevor der Nutzer auf der Route ist.
        // Auf der gepunkteten Strecke bis zum Anfang der Route ist man immer abseits (Anmarsch): Dort nur neu rechnen,
        // wenn man sich entfernt. Ebenso auf dem Stück vom Ende der Route bis zum Ziel (Zielweg).
        bool neuRechnen = _zielweg.Laeuft ? _zielweg.Entfernt(direkt)
            : _anmarsch.Laeuft ? _anmarsch.Entfernt(abstand)
            : NaviLogik.IstAbseitsRoute(abstand, RerouteSchwelleMeter);
        AnmarschZeichnen(lat, lon);
        if (neuRechnen && !_reroutLaeuft
            && Environment.TickCount64 - _letztRerouteMs > 6000 && Environment.TickCount64 - _navStartMs > 10000)
        {
            _letztRerouteMs = Environment.TickCount64;
            Meldung.Notiz("NAV", $"Abseits Route ({abstand:0} m) → Reroute");
            _ = Reroute(lat, lon);
        }

        // Unten-Leiste (maps.me-Stil): Distanz zum Ziel · Restzeit · Ankunft (live aktualisiert).
        double aufWeg = _zielweg.Laeuft ? 0 : rest, ohneWeg = _zielweg.Offen(direkt);
        double restMin = (_navGesamt > 1 ? _navMinuten * aufWeg / _navGesamt : 0) + Zielweg.Minuten(ohneWeg);
        DistZielLabel.Text = FmtKm(aufWeg + ohneWeg);
        ZeitLabel.Text = FmtZeit(restMin);
        AnkunftLabel.Text = DateTime.Now.AddMinutes(restMin).ToString("HH:mm");

        // Ein Rundweg ist erst geschafft, wenn man auch losgegangen ist.
        if ((_weg.Losgegangen || !rundweg) && AmZiel(lat, lon, rest, abstand))
        {
            // Ziel erreicht: einmal ansagen und die Navigation BEENDEN – sonst bliebe der
            // Turn-by-Turn-/Auto-Reroute-Lauf scharf (jede weitere Bewegung würde eine neue
            // Route zum bereits erreichten Ziel berechnen) und der Bildschirm wach.
            if (!_zielAngesagt)
            {
                _zielAngesagt = true;
                if (Einst.Ton) Sprich(NaviText("ansage_ziel_erreicht"));
                NavigationBeenden("Ziel erreicht");   // setzt selbst Status(null) – daher Meldung DANACH setzen
                Status(L.T("st_ziel_erreicht"), autoAus: true);
            }
            return;
        }

        // nächstes Manöver = erstes, das DISTANZMÄSSIG noch vor uns liegt (Logik in NaviLogik):
        // Distanz statt reinem Index-Vergleich ist robust gegen GPS-Sprünge, die idx genau auf
        // einen Manöver-Stützpunkt setzen, und überspringt das Start-Manöver (Distanz 0).
        // Hinter dem Ende der Route gibt es keine mehr.
        int next = _zielweg.Laeuft ? -1 : NaviLogik.NaechstesManoever(_navManoeverBegin, _navKum, idx, entlang);

        if (next >= 0)
        {
            double distNext = NaviLogik.DistanzBisManoever(_navKum, _navManoever[next].BeginIndex, entlang);
            DistNaechstLabel.Text = FmtKm(distNext);
            AbbiegePfeil.Rotation = PfeilWinkel(_navManoever[next].Typ);
            AbbiegePfeil.IsVisible = true;
            AnweisungBox.IsVisible = true;   // Pfeil + Distanz einblenden
            // Watch-Spiegelung: Abbiege-Hinweis als (in-place) Notification → erscheint auf
            // gekoppelten Uhren (Apple Watch / Wear OS / Bluetooth-Uhren), ohne eigene Watch-App.
            string notifTxt = $"{FmtKm(distNext)}: {Saubere(_navManoever[next].Anweisung)}";
            if (notifTxt != _letztNotifText) { _letztNotifText = notifTxt; NaviNotif.Zeige(L.T("notif_navigation"), notifTxt); }
            // Benachrichtigungston: einmal je Manöver, sobald es in den Ansagebereich (<160 m) kommt –
            // unabhängig von den Sprachansagen (Einst.Ton), gesteuert über Einst.Benachrichtigungstoene.
            if (Einst.Benachrichtigungstoene && _tonManoever != next && distNext < 160)
            {
                _tonManoever = next;
                NaviNotif.Signalton();
            }
            // Zweistufige Ansage: Vorab „In N Metern …" (45–160 m), dann am Manöver die Anweisung.
            if (Einst.Ton)
            {
                if (distNext > 45 && distNext < 160 && _vorabGesprochen != next)
                { Sprich(NaviText("ansage_vorab", $"{Math.Round(distNext / 10) * 10:0}", Saubere(_navManoever[next].Anweisung))); _vorabGesprochen = next; }
                else if (distNext <= 45 && _letztGesprochen != next)
                { Sprich(Saubere(_navManoever[next].Anweisung)); _letztGesprochen = next; }
            }
        }
        else
        {
            AnweisungBox.IsVisible = false;   // keine Abbiegung voraus → nur der Route folgen, kein Pfeil
        }
    }

    // Distanz menschenlesbar – respektiert die Einheiten-Einstellung (Logik in Format.Strecke).
    private static string FmtKm(double m) => Format.Strecke(m, Einst.Einheiten == "imperial");

    // Strecken-Zusammenfassung; Eingabe in KILOMETERN (Route/Tour), Ausgabe einheitengerecht.
    private static string FmtKmVon(double km) => FmtKm(km * 1000);

    // Dauer: <1 min, Minuten, oder Stunden:Minuten.
    private static string FmtZeit(double min) => Format.Zeit(min);

    // Drehwinkel des Aufwärts-Pfeils nach Valhalla-Manövertyp (wie Web pfeilWinkel).
    private static double PfeilWinkel(int typ) => typ switch
    {
        9 or 18 or 23 => 45, 10 or 20 => 90, 11 => 135, 12 or 13 => 180,
        14 => -135, 15 or 21 => -90, 16 or 19 or 24 => -45, _ => 0,
    };

    private async Task Reroute(double lat, double lon)
    {
        _reroutLaeuft = true;
        var fahrt = _navPunkte;   // wird während der Anfrage gestoppt oder neu geplant, gilt die Antwort nicht mehr
        Meldung.Notiz("NAV", $"Reroute start (istTour={_istTour})");
        try
        {
            var opt = RouteService.CostingOptionen(Einst.Profil, Einst.Wegtyp,
                Einst.VermeideAutobahn, Einst.VermeideUnbefestigt, Einst.VermeideSchlechteOberflaeche,
                Einst.OffroadProzent);
            if (_istTour && _tourOriginal != null)
            {
                var kum = NavGeo.Kumulativ(_tourOriginal);
                var (idx, _, _) = NavGeo.Projektion(lat, lon, _tourOriginal, kum);
                int ein = NaviLogik.NaechsterIndex(idx, _tourOriginal.Count);
                var rest = _tourOriginal.GetRange(ein, _tourOriginal.Count - ein);
                var r = await RouteService.RouteAsync(lat, lon, _tourOriginal[ein].lat, _tourOriginal[ein].lon,
                    Einst.Profil, opt, Einst.NaviLocale, folge: true);
                if (_seiteLebt && _navAktiv && ReferenceEquals(_navPunkte, fahrt) && r != null && r.Punkte.Count >= 2)   // noch dieselbe Fahrt?
                {
                    var komb = new List<(double lat, double lon)>(r.Punkte);
                    komb.AddRange(rest);
                    // imLauf: Route im Lauf austauschen, OHNE in die „Start"-Vorschau zu fallen (bleibt aktiv).
                    await NavStartGetracet(komb, "", _ankunftText, fit: false, imLauf: true, von: (lat, lon));
                    Status(L.T("st_route_neu"), autoAus: true);
                    if (Einst.Benachrichtigungstoene) NaviNotif.Signalton();   // Hinweis-Ton bei „Route neu"
                }
            }
            else if (_navZiel is { } z)
            {
                var (r, alt) = await RouteService.RouteVollAsync(lat, lon, z.lat, z.lon, Einst.Profil, opt, Einst.NaviLocale, 2, folge: true);
                if (_seiteLebt && _navAktiv && ReferenceEquals(_navPunkte, fahrt) && r != null && r.Punkte.Count >= 2)   // noch dieselbe Fahrt?
                {
                    _alternativen = alt; _navMinuten = r.Minuten; _anfrageStart = (lat, lon);
                    var (km, minuten) = MitZielweg(r);
                    var ank = DateTime.Now.AddMinutes(minuten).ToString("HH:mm");
                    // imLauf: Route im Lauf austauschen, OHNE in die „Start"-Vorschau zu fallen (bleibt aktiv).
                    NavStart(r.Punkte, r.Manoever, L.T("route_zusammenfassung", FmtKmVon(km), minuten), ank, fitKamera: false, imLauf: true);
                    Status(L.T("st_route_neu"), autoAus: true);
                    if (Einst.Benachrichtigungstoene) NaviNotif.Signalton();   // Hinweis-Ton bei „Route neu"
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Meldung.Nebenbei("Route neu berechnen", ex);
            Status(L.T("st_routing_nicht_erreichbar"), autoAus: true);
        }
        finally { _reroutLaeuft = false; _letztRerouteMs = Environment.TickCount64; }   // auch nach Fehler 6 s Ruhe
    }

    // Valhalla sagt bei Rad „Radeln" – wie die Web-Navi auf „Fahren" glätten.
    private static string Saubere(string anw) => anw.Replace("Radeln", "Fahren").Replace("radeln", "fahren");

    /// <summary>Setzt eine Geometrie als Tour-Route, holt echte Manöver per Trace.
    /// <paramref name="imLauf"/>: Reroute während aktiver Navigation → aktiv bleiben (keine Vorschau).
    /// <paramref name="von"/>: Standort, von dem aus eine Anfahrt vorangestellt ist (gepunktete Linie bis zu ihrem Anfang).</summary>
    private async Task NavStartGetracet(List<(double lat, double lon)> punkte, string info, string ank, bool fit, bool imLauf = false,
        (double lat, double lon)? von = null)
    {
        // Feste Route (Tour, umgekehrt): Sie beginnt nicht mehr am Standort. Sonst plante die GPS-Korrektur der Vorschau
        // neu – nach „Richtung" vom Standort zum alten Start, also 0 m (Emulator, 30.12.2026).
        _navStartGeo = null;
        string costing = Einst.Profil is "auto" or "bicycle" ? Einst.Profil : "pedestrian";
        RouteErgebnis? tr = null;
        try { tr = await RouteService.TraceAsync(punkte, costing, Einst.NaviLocale, folge: true); }   // Folge (Tour zählt schon)
        catch (Exception ex) { Debug.WriteLine(ex); }
        var pts = tr != null && tr.Punkte.Count >= 2 ? tr.Punkte : punkte;
        var man = tr?.Manoever ?? new List<Manoever>();
        _istTour = true; _tourOriginal = pts; _navZiel = pts[^1]; _alternativen.Clear();
        _navMinuten = tr?.Minuten ?? _navMinuten;
        _anfrageStart = von;
        NavStart(pts, man, info, ank, fit, imLauf);
    }

    private async Task HoeheLaden(List<(double lat, double lon)> pts)
    {
        try
        {
            var profil = await HoeheService.ProfilAsync(pts);
            if (!_seiteLebt || !ReferenceEquals(_navPunkte, pts)) return;   // Seite verlassen, beendet oder andere Route gewählt
            _hoehe.Daten = profil;
            HoeheView.Invalidate();
            if (profil.Count > 1)
            {
                double auf = 0, ab = 0;
                for (int i = 1; i < profil.Count; i++)
                {
                    double d = profil[i].hoehe - profil[i - 1].hoehe;
                    if (d > 0) auf += d; else ab -= d;
                }
                HoeheInfo.Text = L.T("mp_hoehenprofil_werte", auf, ab);
                HoeheBlock.IsVisible = true;
            }
            else HoeheBlock.IsVisible = false;   // keine Höhendaten → Block ausblenden
        }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Nebenbei("Höhenprofil laden", ex); }
    }

    // ---- Aufklapp-Schublade (maps.me-Stil): halbhoch, Griff tippen = zu/auf, wischen = ziehen ----
    private double _sheetHoehe;            // volle Höhe der Schublade (~halbe Seite)
    private const double SheetPeek = 118;  // sichtbarer „Peek" im eingeklappten Zustand (Griff + Summary)
    private bool _sheetOffen;
    private double _panBasis;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (height > 0)
        {
            _sheetHoehe = height * 0.55;          // ~halbe Bildschirmhöhe
            NaviPanel.HeightRequest = _sheetHoehe;
            if (!_sheetOffen) NaviPanel.TranslationY = _sheetHoehe - SheetPeek;   // eingeklappt halten
        }
    }

    /// <summary>Beim ersten Öffnen ist die Seite noch nicht vermessen: Die Schublade bliebe offen stehen, und die
    /// Karte könnte nicht auf die Route zoomen (Tourstart im Flugmodus, Emulator, 30.12.2026). Höchstens 2 s.</summary>
    private async Task GroesseAbwarten()
    {
        for (int i = 0; i < 40 && (_sheetHoehe <= 0 || MapCtrl.Map?.Navigator.Viewport.Width is not > 0); i++)
            await Task.Delay(50);
    }

    private void SheetSetzen(bool offen, bool animiert = true)
    {
        _sheetOffen = offen;
        double ziel = offen ? 0 : Math.Max(0, _sheetHoehe - SheetPeek);
        if (animiert) _ = NaviPanel.TranslateToAsync(0, ziel, 220, Easing.CubicOut);
        else NaviPanel.TranslationY = ziel;
        if (offen) HoeheView.Invalidate();
    }

    private void OnNaviPanel(object? sender, EventArgs e) => SheetSetzen(!_sheetOffen);

    private void OnNaviPanelPan(object? sender, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _panBasis = NaviPanel.TranslationY;
                break;
            case GestureStatus.Running:
                NaviPanel.TranslationY = Math.Clamp(_panBasis + e.TotalY, 0, Math.Max(0, _sheetHoehe - SheetPeek));
                break;
            case GestureStatus.Completed:
                SheetSetzen(NaviPanel.TranslationY < (_sheetHoehe - SheetPeek) / 2);   // näher an offen → offen
                break;
        }
    }

    // Passende TTS-Stimme zur NAVIGATIONS-Sprache (asynchron aufgelöst + gecacht). Die Ansagen
    // sollen in der Navi-Sprache klingen, NICHT in der App-Oberflächen- oder Gerätesprache.
    private Locale? _ttsLocale;
    private string _ttsLocaleFuer = "";

    private async void TtsLocaleAufloesen(string sprache)
    {
        _ttsLocaleFuer = sprache;   // sofort markieren → keine Doppel-Auflösung bei schnellen Ansagen
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            _ttsLocale = locales.FirstOrDefault(x => Sprachen.Finde(sprache).PasstZu(x.Language));
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    private void Sprich(string text)
    {
        try
        {
            // Stimme passend zur Navi-Sprache wählen (asynchron auflösen + cachen). Solange noch nicht
            // aufgelöst, spricht das Gerät in seiner Standardstimme – ab der nächsten Ansage korrekt.
            if (_ttsLocaleFuer != Einst.NaviSprache) { _ttsLocale = null; TtsLocaleAufloesen(Einst.NaviSprache); }
            var opt = new SpeechOptions { Volume = (float)Math.Clamp(Einst.Ansagelautstaerke, 0, 1) };
            if (_ttsLocale != null && _ttsLocaleFuer == Einst.NaviSprache) opt.Locale = _ttsLocale;
            _ = TextToSpeech.Default.SpeakAsync(text, opt);
        }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Sprachansage", ex); }
    }

    // Ansage-Text in der NAVIGATIONS-Sprache (nicht in der App-Oberflächensprache). Die gesprochenen
    // Texte sollen zur Navi-Sprache passen, daher direkt aus der Texte-Tabelle in Einst.NaviSprache.
    private static string NaviText(string key) => Texte.Hole(key, Einst.NaviSprache);

    private static string NaviText(string key, params object[] args)
    {
        var muster = Texte.Hole(key, Einst.NaviSprache);
        try { return string.Format(muster, args); }
        catch (FormatException) { return muster; }
    }

    // „Stop" beendet die Turn-by-Turn-Navigation, kehrt aber zur Routen-VORSCHAU zurück
    // (maps.me-Stil): Panel + Route bleiben sichtbar, der „Start"-Knopf erscheint wieder,
    // damit man dieselbe Route neu starten oder ein neues Ziel wählen kann.
    // „Stop" beendet die Navigation und kehrt zur START-Seite zurück (nicht in die Vorschau mit „Start").
    private async void OnStop(object? sender, EventArgs e)
    {
        NavigationBeenden("Stop-Knopf");
        try { await Shell.Current.GoToAsync("//start"); }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Zur Startseite wechseln", ex); }
    }

    // „Zurück"-Knopf (nur in der Vorschau): zurück zur Start-/Übersichtsseite.
    private async void OnZurueck(object? sender, EventArgs e)
    {
        try { await Shell.Current.GoToAsync("//start"); }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Zur Startseite wechseln", ex); }
    }

    private void NavigationBeenden(string grund = "")
    {
        Meldung.Notiz("NAV", $"Navigation beendet: {(string.IsNullOrEmpty(grund) ? "—" : grund)} (warAktiv={_navAktiv})");
        _navPunkte = null; _navKum = null; _navManoever = new(); _navManoeverBegin = Array.Empty<int>();
        _letztGesprochen = -1; _zielAngesagt = false; _tonManoever = -1; _startUeberschreibung = null;
        _letztNotifText = ""; NaviNotif.Aus();   // Watch-Hinweis entfernen
        _alternativen.Clear(); AltChip.IsVisible = false;
        VorschlaegeVerwerfen();   // Routenvorschläge + Chips verwerfen
        _navStartGeo = null;      // keine Vorschau-Neuberechnung mehr
        _navAktiv = false;
        _routeLayer.Features = new List<IFeature>();
        _routeLayer.DataHasChanged();
        AnmarschEnde();
        ZielEnde();
        RichtungAus();   // Richtungspfeil entfernen
        AnweisungBox.IsVisible = false;
        RichtungBtn.IsVisible = false;   // ohne Route kein Richtungs-Umkehr-Knopf
        NaviPanel.IsVisible = false;
        SheetSetzen(false, animiert: false);   // Schublade eingeklappt zurücksetzen
        Status(null);
        try { DeviceDisplay.Current.KeepScreenOn = false; } catch (Exception ex) { Debug.WriteLine(ex); }
    }

    private void AltAnzeigen()
    {
        // Alternativrouten-Hinweis („Alternative: …") auf Wunsch des Nutzers NICHT anzeigen.
        AltChip.IsVisible = false;
    }

    private void OnAltWaehlen(object? sender, EventArgs e)
    {
        if (_alternativen.Count == 0 || _navPunkte == null) return;
        var neu = _alternativen[0];
        var rest = new List<RouteErgebnis>(_alternativen.Skip(1));
        rest.Add(new RouteErgebnis(_navPunkte, _navGesamt / 1000.0, _navMinuten, _navManoever));   // bisherige Haupt → Alternative
        _alternativen = rest;
        _navZiel = neu.Punkte[^1]; _navMinuten = neu.Minuten;
        var ank = DateTime.Now.AddMinutes(neu.Minuten).ToString("HH:mm");
        NavStart(neu.Punkte, neu.Manoever, $"{FmtKmVon(neu.Km)} · {neu.Minuten:0} min", ank, fitKamera: false);
    }

    private async void OnUmkehr(object? sender, EventArgs e)
    {
        if (_navPunkte == null) return;
        Meldung.Notiz("NAV", $"Navigationsrichtung umkehren ({_navPunkte.Count} Pkt, warAktiv={_navAktiv})");
        var umgekehrt = new List<(double lat, double lon)>(_navPunkte);
        umgekehrt.Reverse();
        _tourGanz = _tourGanz == null ? umgekehrt : Enumerable.Reverse(_tourGanz).ToList();
        // Landet bewusst in der VORSCHAU (Start-Knopf): die umgekehrte Route wird neu getracet (korrekte
        // Rückwärts-Manöver) und kann dann in der Gegenrichtung gestartet werden – für Ziel-Routen wie Touren.
        await NavStartGetracet(umgekehrt, L.T("mp_route_umgekehrt"), _ankunftText, fit: true);
        Status(L.T("st_route_umgekehrt"), autoAus: true);
    }

    // Tour-Anfahrt: zum Startpunkt der Tour …
    private async void OnZumStart(object? sender, EventArgs e)
    {
        var tour = _tourGanz ?? _navPunkte;
        if (tour == null || tour.Count == 0) return;
        await AnfahrtUndTour(tour[0].lat, tour[0].lon, new List<(double lat, double lon)>(tour));
    }

    // ---- Letzte Ziele (lokal, ohne Login) ----------------------------------
    // Ziel merken; ist kein Name bekannt (z. B. Karten-Tipp), best-effort per Reverse-Geocoding.
    private async Task ZielMerkenMitName(double lat, double lon, string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            try { name = await GeocodeService.ReverseAsync(lat, lon); } catch (Exception ex) { Debug.WriteLine(ex); }
        }
        if (_navZiel == (lat, lon) && !string.IsNullOrEmpty(name)) { _zielName = name; ZielZeileSetzen(); }
        ZielMerken(lat, lon, string.IsNullOrEmpty(name) ? L.T("ziel") : name);
    }

    private void ZielMerken(double lat, double lon, string name)
    {
        try
        {
            var liste = LetzteZiele();
            liste.RemoveAll(z => Math.Abs(z.lat - lat) < 1e-5 && Math.Abs(z.lon - lon) < 1e-5);
            liste.Insert(0, (lat, lon, name));
            if (liste.Count > 5) liste = liste.GetRange(0, 5);
            var arr = liste.Select(z => new { z.lat, z.lon, z.name });
            Preferences.Set("ziele", System.Text.Json.JsonSerializer.Serialize(arr));
        }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Letztes Ziel speichern", ex); }
    }

    private List<(double lat, double lon, string name)> LetzteZiele()
    {
        var liste = new List<(double, double, string)>();
        try
        {
            var roh = Preferences.Get("ziele", "");
            if (string.IsNullOrEmpty(roh)) return liste;
            using var doc = System.Text.Json.JsonDocument.Parse(roh);
            foreach (var e in doc.RootElement.EnumerateArray())
                liste.Add((e.GetProperty("lat").GetDouble(), e.GetProperty("lon").GetDouble(),
                    e.TryGetProperty("name", out var n) ? n.GetString() ?? L.T("ziel") : L.T("ziel")));
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        return liste;
    }

    // … bzw. zum nächstgelegenen noch ausstehenden Routenpunkt.
    private async void OnZumNaechsten(object? sender, EventArgs e)
    {
        if (_navPunkte == null || _navKum == null || _letzteGeo == null) return;
        var (idx, _, _) = NavGeo.Projektion(_letzteGeo.Value.lat, _letzteGeo.Value.lon, _navPunkte, _navKum);
        int ein = NaviLogik.NaechsterIndex(idx, _navPunkte.Count);
        var rest = _navPunkte.GetRange(ein, _navPunkte.Count - ein);
        await AnfahrtUndTour(_navPunkte[ein].lat, _navPunkte[ein].lon, rest);
    }

    // Routet GPS → Zielpunkt und hängt den Tour-Rest an (eine durchgehende Route).
    private async Task AnfahrtUndTour(double zlat, double zlon, List<(double lat, double lon)> rest)
    {
        if (_letzteGeo == null) { Status(L.T("st_noch_kein_gps"), autoAus: true); return; }
        Status(L.T("st_anfahrt_berechnet"));
        try
        {
            var opt = RouteService.CostingOptionen(Einst.Profil, Einst.Wegtyp,
                Einst.VermeideAutobahn, Einst.VermeideUnbefestigt, Einst.VermeideSchlechteOberflaeche,
                Einst.OffroadProzent);
            var von = _letzteGeo.Value;
            var r = await RouteService.RouteAsync(von.lat, von.lon, zlat, zlon,
                Einst.Profil, opt, Einst.NaviLocale, folge: true);
            if (r == null || r.Punkte.Count < 2) { Status(L.T("st_keine_anfahrt"), autoAus: true); return; }
            var komb = new List<(double lat, double lon)>(r.Punkte);
            komb.AddRange(rest);
            var ank = DateTime.Now.AddMinutes(r.Minuten).ToString("HH:mm");
            await NavStartGetracet(komb, L.T("mp_anfahrt_tour"), ank, fit: true, von: von);   // echte Manöver der ganzen Strecke
            Status(null);
        }
        catch (Exception ex) { Debug.WriteLine(ex); Status(L.T("st_anfahrt_nicht_erreichbar"), autoAus: true); }
    }
}
