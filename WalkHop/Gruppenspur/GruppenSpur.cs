namespace WalkHop;

/// <summary>Teilt den eigenen Weg mit der Gruppe und holt die Wege der anderen (Konzept: djangoCode/Doc/konzept-gruppenspur.md).
///
/// Jede GPS-Messung kommt über <see cref="GpsVerteiler"/> herein, auf dem iPhone auch bei gesperrtem Bildschirm.
/// Gesendet wird höchstens jede Minute und nie auf dem Hauptfaden. Was ohne Netz liegen bleibt (Beitritt, Punkte,
/// Austritt, neuer Name), holt der nächste Abgleich nach.</summary>
public static class GruppenSpur
{
    /// <summary>In diesen Grenzen lässt der Server die Gruppengröße einstellen (djangoCode/core/gruppenspur.py).</summary>
    public const int MinMitglieder = 2, MaxMitglieder = 50;

    private const long SendeAbstandMs = 60_000, LeseAbstandMs = 60_000;
    private const double MaxOrtUngenauM = 100;
    private const double OrtNeuAbM = 20;       // wer steht, meldet sich nur alle 5 Minuten; das spart Akku und allen das Nachladen
    private const long OrtNeuAbS = 300;

    private static readonly SpurDienst _dienst = new(AppConfig.ApiBase);
    private static readonly WegVorrat _vorrat = new(Path.Combine(FileSystem.AppDataDirectory, "gruppenspur.json"));
    private static readonly object _sperre = new();
    private static readonly SemaphoreSlim _einerGleichtAb = new(1, 1);
    private static WegSammler _sammler = new();
    private static SpurPunkt? _ortGesendet;
    private static long _letzterAbgleichMs = -SendeAbstandMs, _letztesLesenMs = -LeseAbstandMs;
    private static int _gewuenscht;   // 1 = seit Beginn des laufenden Abgleichs kam ein neuer Anstoß
    private static volatile SpurStand? _stand;

    /// <summary>Neue Wege, Pause, Zustimmung oder Austritt; auf dem UI-Faden.</summary>
    public static event Action? Geaendert;

    /// <summary>Letzter bekannter Stand der Gruppe; null, solange keiner geladen ist.</summary>
    public static SpurStand? Stand => _stand;

    /// <summary>Hat der Nutzer dem Teilen seines Weges in der aktuellen Gruppe zugestimmt?</summary>
    public static bool Zugestimmt => GruppeLive.Aktiv && Einst.GruppenZustimmung == GruppeLive.Code;

    /// <summary>Pause gilt für den Weg und für die Live-Position.</summary>
    public static bool Pausiert
    {
        get => Einst.GruppenPause;
        set
        {
            if (Einst.GruppenPause == value) return;
            Einst.GruppenPause = value;
            lock (_sperre) _sammler = new WegSammler();   // die Strecke während der Pause gehört nicht zum Weg
            Melden();
        }
    }

    /// <summary>Neue GPS-Messung. Kehrt sofort zurück; darf von jedem Faden kommen.</summary>
    public static void Neu(double lat, double lon, double genauigkeit, DateTimeOffset zeit)
    {
        if (!Zugestimmt || Pausiert) return;
        long s = zeit.ToUnixTimeSeconds();
        lock (_sperre)
        {
            _vorrat.Fuer(GruppeLive.Code);
            if (genauigkeit <= MaxOrtUngenauM) _vorrat.OrtSetzen(new SpurPunkt(s, lat, lon));
            if (_sammler.Neu(lat, lon, genauigkeit, s) is { } punkt) _vorrat.Dazu(punkt);
        }
        if (Environment.TickCount64 - Interlocked.Read(ref _letzterAbgleichMs) >= SendeAbstandMs) Anstossen();
    }

    /// <summary>Der Nutzer hat zugestimmt: ab jetzt sammeln, sofort beitreten.</summary>
    public static void Zustimmen()
    {
        Einst.GruppenZustimmung = GruppeLive.Code;
        Einst.GruppenPause = false;
        lock (_sperre) _sammler = new WegSammler();
        Melden();
        Anstossen();
    }

    /// <summary>Meldet das Handy aus der bisherigen Gruppe ab; der Server löscht dabei den Weg. Ohne Netz bleibt die
    /// Abmeldung vorgemerkt.</summary>
    public static void Abmelden()
    {
        AbmeldungMerken(GruppeLive.Code, Einst.GruppenSchluessel);
        Vergessen();
        Anstossen();
    }

    private static void Vergessen()
    {
        Einst.GruppenSchluessel = Einst.GruppenZustimmung = Einst.GruppenNameGemeldet = "";
        Einst.GruppenPause = false;
        lock (_sperre)
        {
            _vorrat.Leeren();
            _sammler = new WegSammler();
            _ortGesendet = null;
        }
        _stand = null;
        Interlocked.Exchange(ref _letztesLesenMs, -LeseAbstandMs);
        Melden();
    }

    private static void AbmeldungMerken(string code, string schluessel)
    {
        if (code.Length == 0 || schluessel.Length == 0) return;
        lock (_sperre) Einst.OffeneAbmeldungen += $"{code}|{schluessel};";
    }

    /// <summary>Gleicht im Hintergrund mit dem Server ab. Läuft schon ein Abgleich, hängt er noch einen an.</summary>
    public static void Anstossen()
    {
        Interlocked.Exchange(ref _letzterAbgleichMs, Environment.TickCount64);
        _ = Task.Run(AbgleichAsync);
    }

    private static async Task AbgleichAsync()
    {
        Interlocked.Exchange(ref _gewuenscht, 1);
        while (Volatile.Read(ref _gewuenscht) == 1 && await _einerGleichtAb.WaitAsync(0))
        {
            try { while (Interlocked.Exchange(ref _gewuenscht, 0) == 1) await EinAbgleichAsync(); }
            finally { _einerGleichtAb.Release(); }
        }
    }

    private static async Task EinAbgleichAsync()
    {
        try
        {
            await AbmeldungenNachholenAsync();
            if (!Zugestimmt) return;
            string code = GruppeLive.Code;
            string schluessel = await SchluesselAsync(code);
            if (schluessel.Length == 0) return;
            await NameMeldenAsync(code, schluessel);
            if (!Pausiert) await SendenAsync(code, schluessel);
        }
        catch (Exception ex) { Meldung.Notiz("GRUPPE", $"Abgleich: {ex.GetType().Name} {ex.Message}"); }
    }

    private static async Task AbmeldungenNachholenAsync()
    {
        foreach (var offen in Einst.OffeneAbmeldungen.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var teile = offen.Split('|');
            if (teile.Length == 2 && await _dienst.VerlassenAsync(teile[0], teile[1]) == SpurErgebnis.Spaeter) continue;
            lock (_sperre) Einst.OffeneAbmeldungen = Einst.OffeneAbmeldungen.Replace(offen + ";", "");
        }
    }

    // Der Schlüssel aus dem Beitritt; ohne Netz "". Wer währenddessen die Gruppe verlässt, wird gleich wieder abgemeldet.
    private static async Task<string> SchluesselAsync(string code)
    {
        if (Einst.GruppenSchluessel.Length > 0) return Einst.GruppenSchluessel;
        string name = GruppeLive.Anzeigename();
        var (ergebnis, neu) = await _dienst.BeitretenAsync(code, name, Einst.GruppenGroesse);
        if (ergebnis == SpurErgebnis.Voll)
        {
            Einst.GruppenZustimmung = "";   // nicht jede Minute neu versuchen; der Knopf in den Einstellungen tut es wieder
            Hinweis(L.T("gruppe_voll"));
            Melden();
        }
        if (neu.Length == 0) return "";
        if (GruppeLive.Code != code || !Zugestimmt)
        {
            AbmeldungMerken(code, neu);
            await AbmeldungenNachholenAsync();
            return "";
        }
        Einst.GruppenSchluessel = neu;
        Einst.GruppenNameGemeldet = name;
        Interlocked.Exchange(ref _letztesLesenMs, -LeseAbstandMs);
        Meldung.Notiz("GRUPPE", "Gruppenspur: beigetreten");
        Melden();
        return neu;
    }

    private static async Task NameMeldenAsync(string code, string schluessel)
    {
        string name = GruppeLive.Anzeigename();
        if (name == Einst.GruppenNameGemeldet) return;
        if (await _dienst.UmbenennenAsync(code, schluessel, name) == SpurErgebnis.Ok && GruppeLive.Code == code)
            Einst.GruppenNameGemeldet = name;
    }

    private static async Task SendenAsync(string code, string schluessel)
    {
        var (punkte, ort) = _vorrat.Stand();
        if (punkte.Length == 0 && !OrtLohnt(ort)) return;
        var ergebnis = await _dienst.SendenAsync(code, schluessel, punkte, ort);
        if (ergebnis == SpurErgebnis.Ok)
        {
            _vorrat.Bestaetigt(code, punkte);
            lock (_sperre) _ortGesendet = ort;
        }
        else if (ergebnis == SpurErgebnis.KeinMitglied) Entfernt(code);
    }

    private static bool OrtLohnt(SpurPunkt? ort)
    {
        if (ort is not { } neu) return false;
        lock (_sperre)
            return _ortGesendet is not { } alt || neu.Zeit - alt.Zeit >= OrtNeuAbS
                || NavGeo.Haversine(alt.Lat, alt.Lon, neu.Lat, neu.Lon) >= OrtNeuAbM;
    }

    /// <summary>Lädt die Wege der anderen, höchstens jede Minute; <paramref name="sofort"/> überspringt die Wartezeit.
    /// False, wenn der Server nicht erreichbar war.</summary>
    public static async Task<bool> LesenAsync(bool sofort = false)
    {
        string code = GruppeLive.Code, schluessel = Einst.GruppenSchluessel;
        if (!Zugestimmt) return true;
        if (schluessel.Length == 0) { if (sofort) Anstossen(); return false; }
        if (!sofort && Environment.TickCount64 - Interlocked.Read(ref _letztesLesenMs) < LeseAbstandMs) return true;
        Interlocked.Exchange(ref _letztesLesenMs, Environment.TickCount64);
        var (ergebnis, stand) = await Task.Run(() => _dienst.LesenAsync(code, schluessel, _stand?.Fassung ?? 0));
        if (GruppeLive.Code != code) return true;   // inzwischen verlassen
        if (ergebnis == SpurErgebnis.KeinMitglied) Entfernt(code);
        if (stand != null) { _stand = stand; Melden(); }
        return ergebnis != SpurErgebnis.Spaeter;
    }

    /// <summary>Löscht den eigenen Weg auf dem Server und dem Handy. False ohne Netz; dann ist nichts gelöscht.</summary>
    public static async Task<bool> WegLoeschenAsync()
    {
        string code = GruppeLive.Code, schluessel = Einst.GruppenSchluessel;
        await _einerGleichtAb.WaitAsync();   // sonst träfe eine laufende Sendung nach dem Löschen ein
        try
        {
            if (schluessel.Length > 0 && await _dienst.WegLoeschenAsync(code, schluessel) != SpurErgebnis.Ok) return false;
            lock (_sperre)
            {
                _vorrat.Leeren();
                _sammler = new WegSammler();
                _ortGesendet = null;
            }
        }
        finally { _einerGleichtAb.Release(); }
        await LesenAsync(sofort: true);
        return true;
    }

    /// <summary>Entfernt ein anderes Mitglied; das darf nur, wer die Gruppe erstellt hat.</summary>
    public static async Task<bool> EntfernenAsync(long id)
    {
        if (await _dienst.EntfernenAsync(GruppeLive.Code, Einst.GruppenSchluessel, id) != SpurErgebnis.Ok) return false;
        await LesenAsync(sofort: true);
        return true;
    }

    /// <summary>Ändert die Größe der aktuellen Gruppe; das darf nur, wer sie erstellt hat.</summary>
    public static async Task<bool> GroesseSetzenAsync(int groesse)
    {
        if (await _dienst.GroesseSetzenAsync(GruppeLive.Code, Einst.GruppenSchluessel, groesse) != SpurErgebnis.Ok) return false;
        await LesenAsync(sofort: true);
        return true;
    }

    // Der Server kennt den Schlüssel nicht mehr: Der Ersteller hat dieses Handy entfernt.
    private static void Entfernt(string code)
    {
        if (GruppeLive.Code != code) return;
        string gruppe = GruppeLive.Name.Length > 0 ? GruppeLive.Name : GruppeLive.Titel;
        Einst.GruppenSchluessel = "";   // nichts mehr abzumelden
        Hauptfaden.Tun(GruppeLive.Verlassen);
        Hinweis(L.T("gruppe_entfernt", gruppe));
    }

    private static void Hinweis(string text) => Hauptfaden.Tun(async () =>
    {
        try
        {
            if (await AktuelleSeite.WartenAsync() is { } seite) await seite.DisplayAlertAsync(L.T("gruppe_titel"), text, L.T("ok"));
        }
        catch (Exception ex) { Meldung.Notiz("GRUPPE", $"Hinweis: {ex.GetType().Name}"); }
    });

    private static void Melden() => Hauptfaden.Tun(() => Geaendert?.Invoke());
}
