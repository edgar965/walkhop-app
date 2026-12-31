using Microsoft.Maui.Storage;

namespace WalkHop;

/// <summary>Persistente App-Einstellungen (überleben Neustart, via Preferences).</summary>
public static class Einst
{
    /// <summary>Sprachansagen an/aus (Default aus – wie in der Web-Navi).</summary>
    public static bool Ton
    {
        get => Preferences.Get("ton", false);
        set => Preferences.Set("ton", value);
    }

    /// <summary>Karte folgt beim Start automatisch dem Standort.</summary>
    public static bool Folgen
    {
        get => Preferences.Get("folgen", true);
        set => Preferences.Set("folgen", value);
    }

    // Standard-/Default-Punkt für die Entfernungsanzeige im Kontextmenü, wenn kein
    // aktueller GPS-Standort verfügbar ist. Default: Berlin, Brandenburger Tor.
    public const double BrandenburgerTorLat = 52.5163;
    public const double BrandenburgerTorLng = 13.3777;
    public static double StandardLat
    {
        get => Preferences.Get("std_lat", BrandenburgerTorLat);
        set => Preferences.Set("std_lat", value);
    }
    public static double StandardLng
    {
        get => Preferences.Get("std_lng", BrandenburgerTorLng);
        set => Preferences.Set("std_lng", value);
    }
    /// <summary>Anzeigename des Standard-Punkts (z. B. „Berlin Mitte" / „eigener Punkt").</summary>
    public static string StandardName
    {
        get => Preferences.Get("std_name", "Berlin Mitte");
        set => Preferences.Set("std_name", value);
    }

    /// <summary>Kartenmodus (Wandern=Default wie in der Web-Navi).</summary>
    public static Kartenmodus Karte
    {
        get
        {
            var m = (Kartenmodus)Preferences.Get("karte", (int)Kartenmodus.Wandern);
            return Enum.IsDefined(m) ? m : Kartenmodus.Wandern;   // 3 war bis 31.12.2026 „Dunkel“
        }
        set => Preferences.Set("karte", (int)value);
    }

    /// <summary>Wanderwege-/Radwege-Overlay einblenden.</summary>
    public static bool Wanderwege
    {
        get => Preferences.Get("wanderwege", false);
        set => Preferences.Set("wanderwege", value);
    }

    /// <summary>Fortbewegung: "pedestrian" | "bicycle" | "auto".</summary>
    public static string Profil
    {
        get => Preferences.Get("profil", "pedestrian");
        set => Preferences.Set("profil", value);
    }

    /// <summary>Fuß-Wegtyp: "fest" | "neutral" | "natur".</summary>
    public static string Wegtyp
    {
        get => Preferences.Get("wegtyp", "neutral");
        set => Preferences.Set("wegtyp", value);
    }

    /// <summary>Auto: Autobahn vermeiden (Kompromiss).</summary>
    public static bool VermeideAutobahn
    {
        get => Preferences.Get("v_autobahn", true);
        set => Preferences.Set("v_autobahn", value);
    }

    /// <summary>Auto: unbefestigte Wege vermeiden.</summary>
    public static bool VermeideUnbefestigt
    {
        get => Preferences.Get("v_unbefestigt", true);
        set => Preferences.Set("v_unbefestigt", value);
    }

    /// <summary>Rad: schlechte Oberflächen vermeiden.</summary>
    public static bool VermeideSchlechteOberflaeche
    {
        get => Preferences.Get("v_oberflaeche", true);
        set => Preferences.Set("v_oberflaeche", value);
    }

    /// <summary>App-Oberflächensprache, Kürzel aus <see cref="Sprachen"/>. Steuert NUR die Bedienoberfläche
    /// (über <see cref="Lokalisierung"/>). Die Navigation (Sprachansagen + Routing-Anweisungen) hat
    /// mit <see cref="NaviSprache"/> eine EIGENE Sprache, die der App-Sprache nur als Default folgt.
    /// Solange der Nutzer nicht selbst gewählt hat (<see cref="SpracheGesetzt"/>), gilt <see cref="StandardSprache"/>.</summary>
    public static string Sprache
    {
        get => Preferences.Get("sprache", StandardSprache);
        set => Preferences.Set("sprache", value);   // legt den Schlüssel an → SpracheGesetzt = true
    }

    /// <summary>Hat der Nutzer die App-Sprache schon einmal explizit gewählt?</summary>
    public static bool SpracheGesetzt => Preferences.ContainsKey("sprache");

    /// <summary>Sprache ohne eigene Wahl: die des Handys, sonst Englisch; für Admins immer Deutsch. InstalledUICulture, weil
    /// <see cref="Lokalisierung"/> die CurrentUICulture auf die App-Sprache umstellt.</summary>
    public static string StandardSprache
        => Auth.IstAdmin ? "de" : Sprachen.Finde(System.Globalization.CultureInfo.InstalledUICulture.TwoLetterISOLanguageName).Kuerzel;

    /// <summary>BCP-47-Code der App-Oberflächensprache aus <see cref="Sprache"/> (allgemeiner
    /// App-Locale). Für Navigation/Ansagen NICHT mehr verwendet – dort gilt <see cref="NaviLocale"/>.</summary>
    public static string Locale => Sprachen.Finde(Sprache).Locale;

    /// <summary>Sprache NUR der Navigation – Sprachansagen (TTS) UND Routing-/Abbiege-Anweisungen
    /// der Valhalla-Engine; Kürzel aus <see cref="Sprachen"/>. Bewusst getrennt von der App-Oberfläche (<see cref="Sprache"/>):
    /// das Umstellen ändert ausschließlich die Navi-Ausgabe, nicht die Bedienoberfläche.
    /// Default = aktuelle App-Sprache (<see cref="Sprache"/>), solange der Nutzer die Navi-Sprache
    /// noch nicht selbst gewählt hat (dann folgt sie automatisch der App-Sprache).</summary>
    public static string NaviSprache
    {
        get => Preferences.Get("navi_sprache", Sprache);
        set => Preferences.Set("navi_sprache", value);
    }

    /// <summary>BCP-47-Code für Valhalla/TTS aus <see cref="NaviSprache"/> (analog <see cref="Locale"/>).</summary>
    public static string NaviLocale => Sprachen.Finde(NaviSprache).Locale;

    // ---- Allgemein (Tab „Allgemein") -------------------------------------
    /// <summary>Maßeinheiten: "metrisch" | "imperial".</summary>
    public static string Einheiten
    {
        get => Preferences.Get("einheiten", "metrisch");
        set => Preferences.Set("einheiten", value);
    }

    /// <summary>Bildschirm bei App-Nutzung nicht sperren (wach halten).</summary>
    public static bool BildschirmWach
    {
        get => Preferences.Get("bildschirm_wach", true);
        set => Preferences.Set("bildschirm_wach", value);
    }

    /// <summary>Kompakter Suchmodus: Suchfeld durch Such-Symbol ersetzen.
    /// (Wirksam: <see cref="UebersichtPage"/> blendet im Peek statt des dauerhaften Suchfelds nur ein
    /// Such-Symbol ein; ein Tipp darauf zeigt das Suchfeld. Wird beim Erscheinen der Seite angewandt.)</summary>
    public static bool KompakteSuche
    {
        get => Preferences.Get("kompakte_suche", false);
        set => Preferences.Set("kompakte_suche", value);
    }

    /// <summary>Gewanderte Wege auf dem Gerät behalten (Reiter „Routen"). Vorgabe an; wer früher „Track automatisch
    /// aufzeichnen" ausgeschaltet hat, bekommt sie ausgeschaltet.</summary>
    public static bool RoutenSpeichern
    {
        get => Preferences.Get("routen_speichern", Preferences.Get("auto_aufnahme", true));
        set => Preferences.Set("routen_speichern", value);
    }

    /// <summary>Abstand der gespeicherten Wegpunkte in Metern: 5, 10 oder 50.
    /// Gemessen am 31.12.2026 an 23 min iPhone-Protokoll: 153, 87 und 21 Punkte je km.</summary>
    public static int RoutenAbstandM
    {
        get => Preferences.Get("routen_abstand", (int)Tagesspur.NormalAbstandM);
        set { Preferences.Set("routen_abstand", value); Tagesweg.AbstandGeaendert(); }
    }

    /// <summary>Routen zusätzlich im Konto ablegen. Vorgabe aus; das Einschalten ist die Einwilligung dazu.</summary>
    public static bool RoutenAufServer
    {
        get => Preferences.Get("routen_server", false);
        set => Preferences.Set("routen_server", value);
    }

    /// <summary>Foto-Ebene der Übersichtskarte direkt beim App-Start aktivieren. Standard: AUS
    /// (sonst kostet das Laden/Zeichnen vieler Foto-Marker beim Start unnötig Leistung).</summary>
    public static bool FotosBeimStart
    {
        get => Preferences.Get("fotos_beim_start", false);
        set => Preferences.Set("fotos_beim_start", value);
    }

    /// <summary>Fotos und Routen nur über WLAN hochladen. Ohne WLAN wartet <see cref="RoutenAbgleich"/> bis zum
    /// nächsten Öffnen oder Verlassen der App.</summary>
    public static bool FotosNurWlan
    {
        get => Preferences.Get("fotos_wlan", true);
        set => Preferences.Set("fotos_wlan", value);
    }

    // ---- Navigation (Tab „Navigation") -----------------------------------
    /// <summary>Farbmodus: "auto" | "tag" | "nacht".
    /// Nachts wird die Navigationskarte abgedunkelt (<see cref="EuropaKarte"/>).</summary>
    public static string Farbmodus
    {
        get => Preferences.Get("farbmodus", "auto");
        set => Preferences.Set("farbmodus", value);
    }

    /// <summary>Lautstärke der Sprachansagen (0..1).</summary>
    public static double Ansagelautstaerke
    {
        get => Preferences.Get("ansage_vol", 1.0);
        set => Preferences.Set("ansage_vol", value);
    }

    /// <summary>Benachrichtigungs-/Abbiege-Töne abspielen (Reroute/neue Abbiege-Ansage).
    /// (Wirksam: <see cref="MainPage"/> spielt über <see cref="NaviNotif.Signalton"/> einen kurzen
    /// Hinweis-Ton bei „Route neu berechnet" und bei jedem neuen Abbiege-Manöver. Ton-Wiedergabe
    /// plattformbedingt nur auf Android/iOS; unter Windows ohne Ton.)
    /// Default AUS – der Nutzer wird beim Erststart einmalig gefragt (<see cref="ErstkonfigErledigt"/>).</summary>
    public static bool Benachrichtigungstoene
    {
        get => Preferences.Get("benach_toene", false);
        set => Preferences.Set("benach_toene", value);
    }

    /// <summary>Wurde die einmalige Erst-Konfiguration (Sprachansagen + Abbiege-Töne) nach der
    /// Installation bereits durchlaufen? Default false; wird nach der Erststart-Abfrage auf true
    /// gesetzt und via Preferences persistiert – bleibt bei App-Updates erhalten und wird nur bei
    /// frischer Installation wieder zurückgesetzt.</summary>
    public static bool ErstkonfigErledigt
    {
        get => Preferences.Get("erstkonfig_erledigt", false);
        set => Preferences.Set("erstkonfig_erledigt", value);
    }

    /// <summary>Zurückgelegten Weg („gewanderte Route") als Spur auf der Karte anzeigen (Default an).
    /// (Wirksam: <see cref="MainPage"/> zeichnet die gesammelte GPS-Spur – die Brotkrumen-Linie – in
    /// <see cref="Kartenfarbe.Gewandert"/>; aus → die Ebene bleibt leer.)</summary>
    public static bool GewanderteAnzeigen
    {
        get => Preferences.Get("gewanderte_anzeigen", true);
        set => Preferences.Set("gewanderte_anzeigen", value);
    }

    /// <summary>Offroad-Bereitschaft in Prozent (0–100): wie stark die Routenberechnung Umwege in Kauf
    /// nimmt, um Wald-/kleine (Rad-)Wege statt der direktesten Strecke zu bevorzugen. Default 30 %.
    /// (Wirksam: fließt in <see cref="RouteService.CostingOptionen"/> als Bevorzugung von Pfaden/Tracks
    /// bzw. – beim Rad – als Meiden von Straßen ein. Valhalla kennt kein hartes Umweg-Budget; der Wert
    /// wirkt als Bevorzugungs-Stärke, kein exakter Prozent-Umweg.)</summary>
    public static int OffroadProzent
    {
        get => Preferences.Get("offroad_prozent", 30);
        set => Preferences.Set("offroad_prozent", value);
    }

    // Entfernt (waren reine Schein-Schalter ohne Wirkung – darum ganz aus der App genommen):
    //  • Kartenansicht "3d"/"2d": Mapsui ist eine 2D-Engine ohne Neigung → keine 3D-Ansicht möglich.
    //  • Schattiertes Relief (Hillshade): keine zuverlässige freie Tile-Quelle verfügbar.
    //  • Hangneigung (Slope-Overlay): keine zuverlässige freie Tile-Quelle verfügbar.
    //  • Bluetooth-Wiedergabe: Audio-Routing wird nicht umgesetzt (Systemroute gilt).
    // Die zugehörigen Properties/Schalter/Texte wurden vollständig entfernt.

    // ---- Karte (Tab „Karte") ---------------------------------------------
    /// <summary>Karte darf manuell gedreht werden (Zwei-Finger-Geste).</summary>
    public static bool ManuelleDrehung
    {
        get => Preferences.Get("manuelle_drehung", true);
        set => Preferences.Set("manuelle_drehung", value);
    }

    // ---- Gruppen-Position (Live-Standort mit der Gruppe teilen) -----------
    /// <summary>Aktiver Gruppen-Code (leer = nicht in einer Gruppe). Solange gesetzt, teilt die
    /// Navigations-Karte die eigene Position und zeigt die Mitglieder als Live-Marker.</summary>
    public static string GruppenCode
    {
        get => Preferences.Get("gruppe_code", "");
        set => Preferences.Set("gruppe_code", value);
    }

    /// <summary>Lesbare Fassung des Gruppen-Codes für Anzeige und Link („Arrecife-4k7mq2xp").</summary>
    public static string GruppenTitel
    {
        get => Preferences.Get("gruppe_titel", "");
        set => Preferences.Set("gruppe_titel", value);
    }

    /// <summary>Gewählter Name der Gruppe („Strandrunde“); leer, wenn keiner gesetzt ist. Der eigene Name darin
    /// steht in <see cref="GruppenName"/>.</summary>
    public static string GruppenBezeichnung
    {
        get => Preferences.Get("gruppe_bezeichnung", "");
        set => Preferences.Set("gruppe_bezeichnung", value);
    }

    /// <summary>Anzeigename in der Gruppe (Default: Konto-Name, sonst „Wanderer").</summary>
    public static string GruppenName
    {
        get => Preferences.Get("gruppe_name", "");
        set => Preferences.Set("gruppe_name", value);
    }

    // ---- Gruppenspur (Klasse GruppenSpur) ----------------------------------
    /// <summary>Geheimer Schlüssel aus dem Beitritt; leer, solange der Server das Handy noch nicht aufgenommen hat.</summary>
    public static string GruppenSchluessel
    {
        get => Preferences.Get("gruppe_schluessel", "");
        set => Preferences.Set("gruppe_schluessel", value);
    }

    /// <summary>Code der Gruppe, in der der Nutzer dem Teilen seines Weges zugestimmt hat.</summary>
    public static string GruppenZustimmung
    {
        get => Preferences.Get("gruppe_zustimmung", "");
        set => Preferences.Set("gruppe_zustimmung", value);
    }

    /// <summary>Code der Gruppe, für die nach dem App-Update schon einmal nachgefragt wurde.</summary>
    public static string GruppenGefragt
    {
        get => Preferences.Get("gruppe_gefragt", "");
        set => Preferences.Set("gruppe_gefragt", value);
    }

    /// <summary>Teilen angehalten, Weg und Live-Position.</summary>
    public static bool GruppenPause
    {
        get => Preferences.Get("gruppe_pause", false);
        set => Preferences.Set("gruppe_pause", value);
    }

    /// <summary>So viele Mitglieder darf eine Gruppe haben, die dieses Handy erstellt. Vorgabe 10: Edgar, 31.12.2026.</summary>
    public static int GruppenGroesse
    {
        get => Preferences.Get("gruppe_groesse", 10);
        set => Preferences.Set("gruppe_groesse", value);
    }

    /// <summary>Eigener Name, wie ihn der Server zuletzt bekommen hat.</summary>
    public static string GruppenNameGemeldet
    {
        get => Preferences.Get("gruppe_name_gemeldet", "");
        set => Preferences.Set("gruppe_name_gemeldet", value);
    }

    /// <summary>Austritte, die der Server noch nicht bestätigt hat: „code|schluessel;“ hintereinander.</summary>
    public static string OffeneAbmeldungen
    {
        get => Preferences.Get("gruppe_abmeldungen", "");
        set => Preferences.Set("gruppe_abmeldungen", value);
    }
}
