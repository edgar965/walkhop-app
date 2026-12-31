using System.Diagnostics;
using Mapsui;
using Mapsui.Projections;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;

namespace WalkHop;

public partial class EinstellungenPage : ContentPage
{
    private static readonly Color Aktiv = Color.FromArgb("#15803d");
    private static readonly Color Inaktiv = Colors.Black;
    private static readonly Color Weiss = Colors.White;
    private bool _laedt;

    // Radius (km) der „Umgebung offline laden"-Funktion rund um den aktuellen Standort.
    // Hält den in der Lade-Logik verwendeten Wert an einer Stelle (Hinweistext „~3 km"
    // steht in der Lokalisierung, Texte.cs → einst_offline_info).
    private const double UmgebungRadiusKm = 3;

    public EinstellungenPage()
    {
        InitializeComponent();
        _laedt = true;
        // Allgemein
        BildschirmSchalter.IsToggled = Einst.BildschirmWach;
        KompaktSchalter.IsToggled = Einst.KompakteSuche;
        FotosStartSchalter.IsToggled = Einst.FotosBeimStart;
        FotosWlanSchalter.IsToggled = Einst.FotosNurWlan;
        SpracheLabelSetzen();
        EinheitenLabelSetzen();
        // Navigation
        FortbewegungMarkieren();
        WegtypMarkieren();
        AutobahnSchalter.IsToggled = Einst.VermeideAutobahn;
        UnbefestigtSchalter.IsToggled = Einst.VermeideUnbefestigt;
        OberflaecheSchalter.IsToggled = Einst.VermeideSchlechteOberflaeche;
        SprachnaviSchalter.IsToggled = Einst.Ton;
        LautstaerkeSlider.Value = Einst.Ansagelautstaerke;
        BenachrichtigungSchalter.IsToggled = Einst.Benachrichtigungstoene;
        OffroadSlider.Value = Einst.OffroadProzent;
        OffroadWertSetzen(Einst.OffroadProzent);
        GewanderteSchalter.IsToggled = Einst.GewanderteAnzeigen;
        NaviSpracheLabelSetzen();
        FarbmodusMarkieren();
        // Karte
        KartenmodusMarkieren();
        OverlaySchalter.IsToggled = Einst.Wanderwege;
        DrehungSchalter.IsToggled = Einst.ManuelleDrehung;
        _laedt = false;

        TabWechseln("allgemein");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Bei Sprachwechsel die imperativ gesetzten Texte (Sprach-/Einheiten-/Konto-/Cache-Labels) neu rendern.
        // Symmetrisch zu OnDisappearing abonnieren (die Seite wird von der Shell zwischengespeichert, der
        // Konstruktor läuft nur einmal) – so bleibt nach Verlassen+Zurückkehren genau EIN Abo bestehen.
        L.Geaendert -= SpracheAngewendet;
        L.Geaendert += SpracheAngewendet;
        // Gruppen-Zustand auch reagieren lassen, wenn er sich extern ändert (z. B. Deep-Link-Beitritt),
        // während der Gruppe-Tab sichtbar ist – sonst zeigte er veraltete Knöpfe/Status.
        GruppeLive.Geaendert -= GruppeGeaendert;
        GruppeLive.Geaendert += GruppeGeaendert;
        GruppeAnzeigen();
        _ = GruppeLive.NameAktualisierenAsync();
        CacheGroesseAnzeigen();
        StandardPunktAnzeigen();
        Entwickler.Anzeigen();
        if (_zumKonto) KontoReiterZeigen();
        if (TabRouten.IsVisible) _ = Routen.LadenAsync();   // inzwischen gelaufen
        await Konto.LadenAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        L.Geaendert -= SpracheAngewendet;   // Sprachwechsel-Abo lösen (kein Leak/Mehrfach-Aufruf)
        GruppeLive.Geaendert -= GruppeGeaendert;
    }

    // ---- Tab-Umschaltung ---------------------------------------------------
    private void OnTab(object? sender, TappedEventArgs e) => TabWechseln(e.Parameter as string ?? "allgemein");

    private void TabWechseln(string name)
    {
        TabAllgemein.IsVisible = name == "allgemein";
        TabOberflaeche.IsVisible = name == "oberflaeche";
        TabNavigation.IsVisible = name == "navigation";
        TabKarte.IsVisible = name == "karte";
        TabRouten.IsVisible = name == "routen";
        TabGruppe.IsVisible = name == "gruppe";
        TabKonto.IsVisible = name == "konto";
        SegSet(SegAllg, LblAllg, name == "allgemein");
        SegSet(SegNavi, LblNavi, name == "navigation");
        SegSet(SegKarte, LblKarte, name == "karte");
        SegSet(SegRouten, LblRouten, name == "routen");
        SegSet(SegGruppe, LblGruppe, name == "gruppe");
        SegSet(SegKonto, LblKonto, name == "konto");
        SegSet(SegOberflaeche, LblOberflaeche, name == "oberflaeche");
        if (name == "gruppe") { GruppeAnzeigen(); _ = GruppeLive.NameAktualisierenAsync(); _ = Spur.LadenAsync(); }
        if (name == "routen") _ = Routen.LadenAsync();
    }

    // Aktives Segment: weißer Pill + grüner, fetter Text; inaktiv: transparent + schwarz (Grau war kaum lesbar).
    internal static void SegSet(Border b, Label l, bool aktiv)
    {
        b.BackgroundColor = aktiv ? Weiss : Colors.Transparent;
        l.TextColor = aktiv ? Aktiv : Inaktiv;
        l.FontAttributes = aktiv ? FontAttributes.Bold : FontAttributes.None;
    }

    // ---- Allgemein ---------------------------------------------------------
    private void OnBildschirm(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.BildschirmWach = e.Value; }
    private void OnKompakt(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.KompakteSuche = e.Value; }
    private void OnFotosStart(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.FotosBeimStart = e.Value; }
    private void OnFotosWlan(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.FotosNurWlan = e.Value; }

    private void OnEinheitenWechseln(object? sender, TappedEventArgs e)
    {
        Einst.Einheiten = Einst.Einheiten == "metrisch" ? "imperial" : "metrisch";
        EinheitenLabelSetzen();
    }

    private void EinheitenLabelSetzen() =>
        EinheitenWert.Text = Einst.Einheiten == "imperial" ? L.T("einheiten_imperial") : L.T("einheiten_metrisch");

    // Bei Laufzeit-Sprachwechsel alle imperativ gesetzten Texte neu rendern (die {loc:Translate}-Bindings
    // aktualisieren sich selbst). Auf dem UI-Thread, da das Event aus beliebigem Kontext kommen kann.
    private void SpracheAngewendet() => Hauptfaden.Tun(() =>
    {
        Ueber.Anzeigen();
        Entwickler.Anzeigen();
        SpracheLabelSetzen();
        NaviSpracheLabelSetzen();
        EinheitenLabelSetzen();
        Oberflaeche.Anzeigen();
        Routen.Anzeigen();
        CacheGroesseAnzeigen();
        StandardPunktAnzeigen();
        Konto.Anzeigen();
    });

    // ---- Navigation --------------------------------------------------------
    private void OnSprachnavi(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.Ton = e.Value; }
    private void OnBenachrichtigung(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.Benachrichtigungstoene = e.Value; }
    private void OnLautstaerke(object? sender, ValueChangedEventArgs e) { if (!_laedt) Einst.Ansagelautstaerke = e.NewValue; }

    // Offroad-Bereitschaft (% Umweg für Wald-/kleine Wege): Slider live in Prozent anzeigen + speichern.
    private void OnOffroad(object? sender, ValueChangedEventArgs e)
    {
        int p = (int)Math.Round(e.NewValue);
        OffroadWertSetzen(p);
        if (!_laedt) Einst.OffroadProzent = p;
    }

    private void OffroadWertSetzen(int p) => OffroadWert.Text = L.T("prozent_wert", p);

    // Die Farbe dazu steht unter Benutzeroberfläche → Routenfarben.
    private void OnGewanderte(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.GewanderteAnzeigen = e.Value; }

    private void OnFarbmodus(object? sender, TappedEventArgs e)
    {
        Einst.Farbmodus = e.Parameter as string ?? "auto";
        FarbmodusMarkieren();
    }

    private void FarbmodusMarkieren()
    {
        SegSet(FmAuto, LblFmAuto, Einst.Farbmodus == "auto");
        SegSet(FmTag, LblFmTag, Einst.Farbmodus == "tag");
        SegSet(FmNacht, LblFmNacht, Einst.Farbmodus == "nacht");
    }

    // ---- Fortbewegung / Wegtyp / Routenoptionen (vom Navi-Sheet hierher verschoben) ----
    private void OnFortbewegung(object? sender, TappedEventArgs e)
    {
        Einst.Profil = e.Parameter as string ?? "pedestrian";
        FortbewegungMarkieren();
    }

    private void FortbewegungMarkieren()
    {
        SegSet(PfFuss, LblPfFuss, Einst.Profil == "pedestrian");
        SegSet(PfRad, LblPfRad, Einst.Profil == "bicycle");
        SegSet(PfAuto, LblPfAuto, Einst.Profil == "auto");
    }

    private void OnWegtypEinst(object? sender, TappedEventArgs e)
    {
        Einst.Wegtyp = e.Parameter as string ?? "neutral";
        WegtypMarkieren();
    }

    private void WegtypMarkieren()
    {
        SegSet(WtFest, LblWtFest, Einst.Wegtyp == "fest");
        SegSet(WtNeutral, LblWtNeutral, Einst.Wegtyp == "neutral");
        SegSet(WtNatur, LblWtNatur, Einst.Wegtyp == "natur");
    }

    private void OnAutobahnEinst(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.VermeideAutobahn = e.Value; }
    private void OnUnbefestigtEinst(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.VermeideUnbefestigt = e.Value; }
    private void OnOberflaecheEinst(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.VermeideSchlechteOberflaeche = e.Value; }

    // ---- Karte -------------------------------------------------------------
    private void OnKartenmodus(object? sender, TappedEventArgs e)
    {
        if (Enum.TryParse<Kartenmodus>(e.Parameter as string, out var m)) Einst.Karte = m;
        KartenmodusMarkieren();
    }

    private void KartenmodusMarkieren()
    {
        SegSet(KmWandern, LblKmWandern, Einst.Karte == Kartenmodus.Wandern);
        SegSet(KmStandard, LblKmStandard, Einst.Karte == Kartenmodus.Standard);
        SegSet(KmSatellit, LblKmSatellit, Einst.Karte == Kartenmodus.Satellit);
    }

    private void OnOverlay(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.Wanderwege = e.Value; }

    private void OnDrehung(object? sender, ToggledEventArgs e) { if (!_laedt) Einst.ManuelleDrehung = e.Value; }

    // ---- Standard-Punkt (Bezugspunkt für Entfernungsanzeige) ----
    private void StandardPunktAnzeigen()
    {
        StandardPunktLabel.Text = L.T("standardpunkt_label",
            Standort.StandardnameAnzeige(Einst.StandardName), Einst.StandardLat, Einst.StandardLng);
    }

    private async void OnStandardAufPosition(object? sender, EventArgs e)
    {
        StandardAufPositionBtn.IsEnabled = false;
        try
        {
            // Berechtigung AKTIV anfordern (nicht still verschlucken): erst prüfen, bei Bedarf anfragen.
            var status = await Ortung.ErlaubnisAsync();
            if (status != PermissionStatus.Granted)
                status = await Ortung.AnfragenAsync();
            if (status != PermissionStatus.Granted)
            {
                await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standort_keine_berechtigung"), L.T("ok"));
                return;
            }

            // Erst die zuletzt bekannte Position (sofort), sonst frischen Fix anfordern. Medium ist
            // Netzwerk-/Fused-fähig (NICHT nur GPS) + längeres Timeout → liefert auch drinnen einen Wert.
            var loc = await Ortung.LetzterAsync()
                      ?? await Ortung.HolenAsync(TimeSpan.FromSeconds(20));
            if (loc != null)
            {
                Einst.StandardLat = loc.Latitude;
                Einst.StandardLng = loc.Longitude;
                Einst.StandardName = "eigener Punkt";
                StandardPunktAnzeigen();
                await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standardpunkt_gesetzt"), L.T("ok"));
            }
            else await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standardpunkt_kein_standort"), L.T("ok"));
        }
        catch (FeatureNotEnabledException ex)   // Ortungsdienste am Gerät ausgeschaltet
        {
            Debug.WriteLine(ex);
            await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standort_gps_aus"), L.T("ok"));
        }
        catch (PermissionException ex)          // Berechtigung fehlt/verweigert
        {
            Debug.WriteLine(ex);
            await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standort_keine_berechtigung"), L.T("ok"));
        }
        catch (Exception ex)                    // alles andere: Fehler NICHT mehr still schlucken
        {
            Debug.WriteLine(ex);
            await DisplayAlertAsync(L.T("standardpunkt_titel"), L.T("standort_fehler"), L.T("ok"));
        }
        finally { StandardAufPositionBtn.IsEnabled = true; }
    }

    private void OnStandardZuruecksetzen(object? sender, EventArgs e)
    {
        Einst.StandardLat = Einst.BrandenburgerTorLat;
        Einst.StandardLng = Einst.BrandenburgerTorLng;
        Einst.StandardName = "Berlin Mitte";
        StandardPunktAnzeigen();
    }
}
