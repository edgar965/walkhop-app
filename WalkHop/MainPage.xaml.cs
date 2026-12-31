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

public partial class MainPage : ContentPage
{
    // OSM-Web-Mercator-Auflösung (Meter/Pixel) bei Zoom 0; /2^z ergibt Stufe z.
    private const double MercatorAufloesungZoom0 = 156543.03392804097;
    private const int HomeZoom = 13;            // Start-Zoom
    private const int ZentrierZoom = 16;        // Zoom beim Zentrieren auf den Standort
    private const double ZielRadiusMeter = 25;  // ab hier gilt das Ziel als erreicht
    private const double RerouteSchwelleMeter = 50;  // Abstand zur Route, ab dem neu geroutet wird (off-route)
    // Richtungspfeil (maps.me-/Web-Konzept): Schaft in Routenfarbe ab der Position nach vorne auf
    // der Route. Grund-Länge; steht eine Abbiegung in Reichweite, wächst er bis dahin.
    private const double VorausMin = 90;        // Grund-Länge des Richtungspfeils (m)
    private const double VorausAbbieg = 150;    // Abbiegung <= so nah → Pfeil bis dahin zeigen
    private const double VorausUeber = 20;      // …und ein Stück darüber hinaus

    private static readonly Microsoft.Maui.Graphics.Color Dunkel = Microsoft.Maui.Graphics.Color.FromArgb("#0f172a");
    private static readonly Microsoft.Maui.Graphics.Color Weiss = Microsoft.Maui.Graphics.Colors.White;
    private static readonly Microsoft.Maui.Graphics.Color Rot = Microsoft.Maui.Graphics.Color.FromArgb("#e2231a");
    private static readonly Microsoft.Maui.Graphics.Color Teal = Microsoft.Maui.Graphics.Color.FromArgb("#0d9488");

    private Mapsui.Map _map = null!;
    private KartenWaechter _waechter = null!;   // gegen eingefrorenes Kartenbild
    private MemoryLayer _positionLayer = null!;   // dezenter grüner Positions-Chevron (Blickrichtung)
    private MemoryLayer _routeLayer = null!;
    private MemoryLayer _tourLayer = null!;        // alle GPS-Tour-Routen (zum Antippen → „abwandern")
    private List<TourInfo> _touren = new();
    private bool _tourenGezeichnet;
    private MemoryLayer _richtungLayer = null!;   // Richtungspfeil (Schaft + Spitze, Routenfarbe) voraus auf der Route
    private readonly TageswegEbene _tagesweg;     // heute gewanderter Weg (unter der Route)
    // Gruppen-Position: eigene Live-Position teilen + Mitglieder als Marker zeigen (Code-basiert).
    private MemoryLayer _gruppeLayer = null!;
    private string _gruppeCode = "";              // aktiver Gruppen-Code (leer = nicht in einer Gruppe)
    private IDispatcherTimer? _gruppeTimer;       // pollt die Mitglieder-Positionen
    private double _gezeichnetHeading = -999;     // zuletzt gezeichnete Blickrichtung (Redraw-Drosselung)
    private double _gedrehtHeading = -999;        // zuletzt gedrehte Kartenrichtung (RotateTo-Drosselung)
    private double _letzteRes = -1;               // zuletzt gezeichnete Auflösung (Chevron-Größen-Redraw)
    private TileLayer _basisLayer = null!;
    private TileLayer _wanderLayer = null!;
    private bool _nachtJetzt;
    private Kartenmodus _modusJetzt;     // aktuell angewandter Kartenmodus (Abgleich mit Einstellungen-Seite)
    private string _profilJetzt = "";    // aktuell angewandtes Fortbewegungsprofil
    private string _ankunftText = "";
    private readonly HoehenProfil _hoehe = new();
    private MPoint? _letztePos;
    private (double lat, double lon)? _letzteGeo;
    private readonly Wegfortschritt _weg = new();   // auf einem Rundweg schon losgegangen?
    private (double lat, double lon)? _startUeberschreibung;   // „Von hier starten"
    private (double lat, double lon)? _navStartGeo;            // Position, aus der die Vorschau-Route berechnet wurde (nur bei GPS-Start)
    private long _letztVorschauNeuMs = -100000;               // Drosselung der Vorschau-Neuberechnung bei Standort-Korrektur
    private double _heading;
    private bool _kompassHatWert;     // erst nach der ersten Kompass-Lesung true (sonst _heading == 0)
    private double _gpsKurs;          // Fahrtrichtung aus GPS (Fallback ohne Kompass)
    private (double lat, double lon)? _letzteKursGeo;   // letzte Position für Kursberechnung aus Bewegung
    private double _letztEntlang;     // zuletzt projizierte Distanz entlang der Route (für Zoom-Redraw)
    private double _pfeilEntlangGezeichnet = -1;   // entlang-Wert des zuletzt GEZEICHNETEN Richtungspfeils (Redraw-Drosselung)
    private bool _folgen, _fahrtrichtung, _vollbild;
    private volatile bool _userBeruehrt;   // Finger berührt die Karte → Kamera nicht programmatisch bewegen
    private long _letzteBeruehrungMs;
    private bool KameraFrei =>
        !_userBeruehrt && Environment.TickCount64 - _letzteBeruehrungMs > 350
        || Environment.TickCount64 - _letzteBeruehrungMs > 4000;   // Auto-Reset bei verpasstem TouchEnded
    private bool _zentrierenNaechsterFix = true;   // erster GPS-Fix (oder Zentrieren ohne Fix) → auf Position zoomen+ausrichten
    private long _letztViewportRedrawMs;           // Debounce für den Kegel-Redraw bei Zoom (gegen Ruckeln)
    private long _letztLangdruckMs;                // Zeitpunkt des letzten Karten-Langdrucks (entkoppelt Langdruck vom Tap)
    // Zoom-Glättung: Route + Richtungspfeil (volle Vektor-Geometrie) während der Zoom-Geste ausblenden.
    private double _letzteZoomRes = -1;
    private bool _vektorenVerborgen;
    private IDispatcherTimer? _zoomTimer;
    private bool _gpsLaeuft, _kompassLaeuft, _berechtigungGeprueft;
    private bool _kompassMoeglich = true;   // false, sobald das Gerät nachweislich keinen Kompass-Sensor hat (kein weiteres Start-Versuchen)
    private bool _positionsSchleifeLaeuft;   // genau eine Live-Positions-Schleife (umgeht den 50-m-Distanzfilter)
    private long _letztGpsLogMs = -100000;   // Drosselung der GPS-Diagnose ins Protokoll
    private volatile bool _seiteLebt;        // Seite sichtbar (OnAppearing…OnDisappearing): Schutz für fire-and-forget-UI-Zugriffe

    // Live-Navigation
    private List<(double lat, double lon)>? _navPunkte;
    private double[]? _navKum;
    private List<Manoever> _navManoever = new();
    private int[] _navManoeverBegin = Array.Empty<int>();   // BeginIndex je Manöver (1× vorberechnet, kein LINQ je GPS-Takt)
    private string _letztNotifText = "";   // letzter an die Uhr gespiegelte Abbiege-Hinweis
    private double _navGesamt;
    private int _letztGesprochen = -1, _vorabGesprochen = -1, _navIdx;
    private int _tonManoever = -1;   // Manöver, für das zuletzt ein Benachrichtigungston gespielt wurde (1×/Manöver)
    private bool _zielAngesagt;
    // Auto-Reroute + Tour-Zustand
    private bool _istTour, _reroutLaeuft;
    private List<(double lat, double lon)>? _tourOriginal;   // was gerade gefahren wird: nach einer Umleitung nur Anfahrt + Rest
    private List<(double lat, double lon)>? _tourGanz;       // die ganze Tour in Gehrichtung, für „Zum Startpunkt"
    private (double lat, double lon)? _navZiel;
    private double _navMinuten;
    // Reroute-Drosselung über eine MONOTONE Uhr (Environment.TickCount64, ms seit Systemstart),
    // nicht DateTime.Now – sonst könnte ein Uhren-/NTP-/DST-Sprung die Sperre verklemmen.
    private long _letztRerouteMs = -10000;
    // Alternativrouten
    private List<RouteErgebnis> _alternativen = new();

    /// <summary>Von der Startseite gewählte Tour, die beim Erscheinen gestartet wird.</summary>
    public static TourInfo? GeplanteTour { get; set; }

    /// <summary>Von der Karte (Kontextmenü „Navigation zu") gesetztes Ziel.</summary>
    public static (double lat, double lon)? GeplantesZiel { get; set; }

    private static MainPage? _aktuell;

    public MainPage()
    {
        InitializeComponent();
        _aktuell = this;
        _folgen = Einst.Folgen;
        _fahrtrichtung = true;   // Karte beim Start in Blickrichtung ausrichten (course-up); Kompass-Knopf schaltet auf Norden um

        _map = new Mapsui.Map();
        // So startet die Navigations-Karte gleich in der gewählten Art, nachts abgedunkelt.
        _modusJetzt = Einst.Karte;
        _nachtJetzt = IstNacht;
        _map.Layers.Add(EuropaKarte.Ebene(_nachtJetzt));   // grobe Grundkarte, auch ohne Internet
        _basisLayer = EuropaKarte.Basis(_modusJetzt, _nachtJetzt);
        QuelleZeigen();
        NaviPanel.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(IsVisible)) QuelleHoeheSetzen(); };
        _map.Layers.Add(_basisLayer);
        _wanderLayer = WanderEbene.Neu();
        _map.Layers.Add(_wanderLayer);
        _profilJetzt = Einst.Profil;   // Ausgangszustand für den Einstellungs-Abgleich
        // Tour-Routen-Overlay (unter der aktiven Route): dezent, antippbar zum „Abwandern".
        _tourLayer = new MemoryLayer("Touren") { Style = null };
        _map.Layers.Add(_tourLayer);
        // Heute gewanderter Weg: ÜBER den Touren, aber UNTER der aktiven Route und dem Positionsmarker.
        _tagesweg = new TageswegEbene(Dispatcher);
        _map.Layers.Add(_tagesweg.Ebene);
        _routeLayer = new MemoryLayer("Route") { Style = null };
        _map.Layers.Add(_routeLayer);
        _map.Layers.Add(AnmarschEbene());   // gepunktete Linie bis zum Anfang der Route
        _map.Layers.Add(ZielwegEbene());    // gepunktete Linie vom Ende der Route bis zum Ziel
        // Richtungspfeil (Routenfarbe): liegt ÜBER der (blauen) Route, aber UNTER dem Positionsmarker.
        _richtungLayer = new MemoryLayer("Richtung") { Style = null };
        _map.Layers.Add(_richtungLayer);
        _map.Layers.Add(ZielEbene());       // Nadel am Ziel
        // Gruppen-Mitglieder (Live-Marker): über der Route/dem Richtungspfeil, aber UNTER dem
        // eigenen Positions-Beam. Style = null: jedes Feature bringt seinen eigenen Style mit.
        _gruppeLayer = new MemoryLayer("Gruppe") { Style = null };
        _map.Layers.Add(_gruppeLayer);
        // Positionsmarker als dezenter grüner Chevron (maps.me-Stil), oben auf allen Ebenen:
        // zeigt über den Kompass die Blickrichtung („wohin ich schaue").
        // Style = null: kein Layer-Default-Symbol (sonst grau/weißer Kreis hinter dem Punkt-Feature).
        _positionLayer = new MemoryLayer("Position") { Style = null };
        _map.Layers.Add(_positionLayer);

        var (bx, by) = SphericalMercator.FromLonLat(13.405, 52.52);
        _map.Home = n => n.CenterOnAndZoomTo(new MPoint(bx, by), Aufloesung(HomeZoom));
        MapCtrl.Map = _map;
        _waechter = new KartenWaechter(MapCtrl, "Navigation");
        // maps.me-Stil: beim 2-Finger-Zoom NICHT mitdrehen (sonst unruhig). Die Karte dreht
        // erst, wenn man bewusst über 30° verdreht – kleine Nebendrehungen beim Zoom werden
        // ignoriert. Bewusstes Drehen funktioniert weiter.
        MapCtrl.UnSnapRotationDegrees = 30;
        MapCtrl.ReSnapRotationDegrees = 8;
        // Mapsuis 200-ms-„Warte-auf-Doppeltipp" abschalten: Tipps (Kontextmenü/Detail) reagieren
        // sofort statt verzögert; Zoom per Pinch (GPU-flüssig). Doppeltipp-Zoom entfällt (es gibt +/- Knöpfe).
        MapCtrl.UseDoubleTap = false;
        // Während der Finger die Karte berührt: keine programmatische Kamera-Bewegung (Folgen/Drehen),
        // sonst kämpft die Live-Schleife gegen die Pinch-Geste → Zittern (maps.me pausiert das ebenso).
        MapCtrl.TouchStarted += (s, e) => { _userBeruehrt = true; _letzteBeruehrungMs = Environment.TickCount64; };
        MapCtrl.TouchEnded += (s, e) => { _userBeruehrt = false; _letzteBeruehrungMs = Environment.TickCount64; };
        _map.Info += AufKarteTipp;
        // Bei Zoom-Änderung den (pixelgroßen) Positions-Chevron neu zeichnen, damit er
        // gleich groß bleibt – sonst behält er die Größe vom letzten GPS-Takt.
        _map.Navigator.ViewportChanged += (s, e) => ViewportGeaendert();
        RotationssperreAktualisieren();   // manuelle Drehung je nach Einstellung sperren

        KompassIconAktualisieren();
        TonIconAktualisieren();
        _gruppeCode = Einst.GruppenCode;   // ggf. zuletzt beigetretene Gruppe fortsetzen
        GruppeIconAktualisieren();
        HoeheView.Drawable = _hoehe;
        // Code-gesetzte Platzhalter mehrsprachig vorbelegen (kein Translate-Binding, da sie zur
        // Laufzeit mit Routeninfo überschrieben werden).
        ZielLabel.Text = L.T("ziel");
        HoeheInfo.Text = L.T("mp_hoehenprofil");
        // Bei Laufzeit-Sprachwechsel die Platzhalter neu setzen, solange keine Route läuft
        // (während aktiver Navigation tragen sie Routeninfos, die nicht überschrieben werden dürfen).
        L.Geaendert += () => Hauptfaden.Tun(() =>
        {
            if (_navPunkte == null) { ZielLabel.Text = L.T("ziel"); HoeheInfo.Text = L.T("mp_hoehenprofil"); }
        });
        LangdruckEinrichten();
#if ANDROID
        WheelZoomEinrichten();
#endif
    }

    // Langdruck → Kontextmenü über Mapsuis eingebautes LongTap-Event. Mapsui erkennt die Geste selbst
    // (kein eigener Touch-Hook nötig), Schwenken/Zoom bleibt unberührt. e.ScreenPosition ist bereits in
    // Mapsui-Screen-Koordinaten → direkt per ScreenToWorld nach Geo.
    private void LangdruckEinrichten()
    {
        MapCtrl.LongTap += (s, e) =>
        {
            _letztLangdruckMs = Environment.TickCount64;   // den evtl. folgenden Tap (Map.Info) unterdrücken
            var welt = _map.Navigator.Viewport.ScreenToWorld(e.ScreenPosition.X, e.ScreenPosition.Y);
            var (lon, lat) = ZuGeo(welt.X, welt.Y);
            Hauptfaden.Tun(() => _ = KontextmenueZeigen(lat, lon));
        };
    }

    private static double Aufloesung(int zoom) => MercatorAufloesungZoom0 / Math.Pow(2, zoom);

    private (double x, double y) ZuMercator(double lat, double lon) => SphericalMercator.FromLonLat(lon, lat);
    private (double lon, double lat) ZuGeo(double x, double y) => SphericalMercator.ToLonLat(x, y);

    // Transiente Status-Pille (unten, nur bei Aktionen) – KEINE dauerhafte GPS-Anzeige.
    private void Status(string? text, bool autoAus = false)
    {
        StatusLabel.Text = text ?? "";
        StatusPille.IsVisible = !string.IsNullOrEmpty(text);
        if (autoAus && StatusPille.IsVisible)
        {
            var meins = text;
            Dispatcher.Spaeter(TimeSpan.FromSeconds(3), () => { if (StatusLabel.Text == meins) Status(null); });
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _seiteLebt = true;
        _waechter.Start();
        // Einstellungen, die sich zwischenzeitlich (Einstellungs-Seite) geändert haben können,
        // beim Zurückkehren auf die Karte anwenden.
        try { DeviceDisplay.Current.KeepScreenOn = Einst.BildschirmWach; } catch (Exception ex) { Debug.WriteLine(ex); }
        RotationssperreAktualisieren();
        _tagesweg.Start();
        KartenEinstellungenAnwenden();   // Kartenmodus/Profil/Overlay aus der Einstellungen-Seite übernehmen
        if (!_berechtigungGeprueft)
        {
            _berechtigungGeprueft = true;
            try
            {
                var s = await Ortung.ErlaubnisAsync();
                if (s != PermissionStatus.Granted) await Ortung.AnfragenAsync();
            }
            catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Standortberechtigung prüfen", ex); }
        }
        await GpsStart();
        KompassStart();
        // Gruppen-Zustand mit den Einstellungen abgleichen (Beitritt/Verlassen passiert jetzt in
        // Einstellungen → Tab „Gruppe"): beigetreten → Polling starten, sonst Marker sicher entfernen.
        // Diese Seite pollt SELBST (eigener _gruppeTimer) und ist KEIN GruppeLive-Konsument → den
        // geteilten GruppeLive-Poller hier pausieren, sonst liefen beide Timer parallel (doppelter Abruf).
        GruppeLive.Pausieren();
        _gruppeCode = Einst.GruppenCode;
        TeilZeile.Anzeigen();
        GruppeLive.Geaendert -= GruppeGewechselt;
        GruppeLive.Geaendert += GruppeGewechselt;
        GruppeIconAktualisieren();
        if (_gruppeCode.Length > 0) GruppeStart(); else GruppeStop();

        if (GeplanteTour != null || GeplantesZiel != null)
        {
            await GroesseAbwarten();
            if (!_seiteLebt) return;
        }
        if (GeplanteTour is { } tour)   // von der Startseite übergebene Tour starten
        {
            GeplanteTour = null;
            await TourStarten(tour);
        }
        else if (GeplantesZiel is { } ziel)   // von der Karte (Kontextmenü „Navigation zu")
        {
            GeplantesZiel = null;
            await RouteZu(ziel.lat, ziel.lon);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Sicherheitsnetz.Geschuetzt(Verschwinden);
    }

    private void Verschwinden()
    {
        _waechter.Stopp();
        if (_navAktiv) Meldung.Notiz("NAV", "Navigationsseite verlassen (OnDisappearing) trotz aktiver Navigation");
        _seiteLebt = false;  // ab hier dürfen fire-and-forget-Fortsetzungen die UI nicht mehr berühren
        SensorenStoppen();   // Lifecycle-Gegenstück zu OnAppearing: Akku/Leaks vermeiden
        GruppeStop();        // Gruppen-Polling pausieren (Code bleibt erhalten)
        GruppeLive.Geaendert -= GruppeGewechselt;
    }

    /// <summary>Beendet eine laufende Navigation + stoppt Sensoren (für „App beenden“).</summary>
    public static void AktiveSitzungBeenden()
    {
        if (_aktuell == null) return;
        Hauptfaden.Tun(() =>
        {
            _aktuell.NavigationBeenden("App beendet (Menü)");
            _aktuell.SensorenStoppen();
        });
    }
}
