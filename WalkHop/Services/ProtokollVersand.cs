using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Networking;

namespace WalkHop;

/// <summary>Schickt Absturzberichte und Protokolle aus dem <see cref="Postausgang"/> an den Server
/// (/navi/applog.json), ohne Fenster und ohne Eingabe.
///
/// Gesendet wird über jede Verbindung, nicht nur WLAN: Ein Absturzbericht ist klein, ein Protokoll hat höchstens
/// 0,5 MB, und unterwegs gäbe es sonst tagelang keinen Bericht. Versucht wird es nach dem Start, nach der
/// Anmeldung, bei der Rückkehr in die App, sobald das Netz wiederkommt, und nach einem Fehlschlag in wachsenden
/// Abständen. Grundprinzip wie CrashReportService der CleanOrga-App (Datei, Versand bei Start und Anmeldung,
/// erledigt erst nach Bestätigung). Der frühere einzige Versuch 10 s nach dem Start ging im Funkloch verloren (29.12.2026).</summary>
internal static class ProtokollVersand
{
    private const int BuendelnMs = 4000;            // kurz aufeinanderfolgende Fehler zusammen schicken
    private const int MindestabstandMs = 60_000;    // höchstens ein Protokoll je Minute nach Fehlern
    private static readonly TimeSpan ErstePause = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LaengstePause = TimeSpan.FromMinutes(15);

    // Die eigentliche Grenze je Bericht setzt SchickenAsync nach dessen Größe.
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };

    private static Postausgang? _ausgang;
    private static TimeSpan _pause = ErstePause;
    private static int _wiederholungGeplant, _fehlerVersandGeplant, _netzBeobachtet;
    private static long _letzterFehlerVersandMs = -600_000;
    private static volatile bool _startruhe = true;   // bis NachStart gesendet hat

    // Erst beim ersten Zugriff anlegen: Der App-Ordner steht beim Laden der Klasse noch nicht überall bereit.
    private static Postausgang Ausgang =>
        _ausgang ??= new Postausgang(Path.Combine(FileSystem.AppDataDirectory, "postausgang"));

    /// <summary>Hebt einen Absturz auf dem Handy auf und versucht gleich zu senden. Das Aufheben ist synchron und
    /// wirft nie. Stirbt die App vor dem Senden, geht der Bericht beim nächsten Start raus.</summary>
    internal static void AbsturzAblegen(string text)
    {
        try { Ausgang.Ablegen(Postausgang.ArtAbsturz, text); Anstossen(); }
        catch (Exception e) { Debug.WriteLine(e); }
    }

    /// <summary>Verschiebt das laufende Protokoll in den Postausgang. Nur aus <see cref="Protokoll"/> aufrufen,
    /// das dabei seine Schreibsperre hält.</summary>
    internal static void ProtokollUebernehmen(string pfad)
    {
        try { Ausgang.Uebernehmen(Postausgang.ArtProtokoll, pfad); }
        catch (Exception e) { Debug.WriteLine(e); }
    }

    /// <summary>Erster Versuch nach dem App-Start. Wartet kurz, damit der Kaltstart nicht darum konkurriert, bei
    /// einem Absturz kürzer: Stürzt die App immer wieder früh ab, käme sonst nie ein Bericht an.</summary>
    internal static void NachStart() => _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(Ausgang.Abstuerze > 0 ? 2_000 : 10_000);
        }
        catch (Exception e) { Debug.WriteLine(e); }
        _startruhe = false;
        Anstossen();
    });

    /// <summary>Sendet, sobald das Netz wiederkommt. Beim Anlegen des Fensters aufrufen (Hauptfaden).</summary>
    internal static void NetzBeobachten()
    {
        if (Interlocked.Exchange(ref _netzBeobachtet, 1) == 1) return;
        try
        {
            Connectivity.Current.ConnectivityChanged += (_, e) =>
            { if (e.NetworkAccess == NetworkAccess.Internet) Anstossen(); };
        }
        catch (Exception e) { Debug.WriteLine(e); }
    }

    /// <summary>Schickt im Hintergrund, was noch wartet. Billig, wenn nichts wartet. In den ersten Sekunden nach
    /// dem Start tut der Aufruf nichts, dann übernimmt <see cref="NachStart"/>.</summary>
    internal static void Anstossen()
    {
        if (_startruhe) return;
        _ = Task.Run(async () =>
        {
            try { await LeerenAsync(); }
            catch (Exception e) { Debug.WriteLine(e); }
        });
    }

    /// <summary>Nach einem gemeldeten Fehler: kurz sammeln, dann das Protokoll schicken.</summary>
    internal static void NachFehler()
    {
        if (Interlocked.Exchange(ref _fehlerVersandGeplant, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(BuendelnMs);
                long rest = MindestabstandMs - (Environment.TickCount64 - Interlocked.Read(ref _letzterFehlerVersandMs));
                if (rest > 0) await Task.Delay((int)rest);
            }
            finally { Interlocked.Exchange(ref _fehlerVersandGeplant, 0); }
            Interlocked.Exchange(ref _letzterFehlerVersandMs, Environment.TickCount64);
            try { await SendenAsync(); }
            catch (Exception e) { Debug.WriteLine(e); }
        });
    }

    /// <summary>Schickt das Protokoll ohne Sammelpause, solange die App noch lebt (Hänger: iOS beendet sie nach
    /// 10 bis 20 s). Ging in der letzten Minute schon eins raus, gilt der normale Abstand.</summary>
    internal static void Sofort()
    {
        long jetzt = Environment.TickCount64;
        if (jetzt - Interlocked.Read(ref _letzterFehlerVersandMs) < MindestabstandMs) { NachFehler(); return; }
        Interlocked.Exchange(ref _letzterFehlerVersandMs, jetzt);
        _ = Task.Run(async () =>
        {
            try { await SendenAsync(); }
            catch (Exception e) { Debug.WriteLine(e); }
        });
    }

    /// <summary>Schickt das laufende Protokoll und alles, was noch wartet. true, wenn alles angekommen ist.
    /// Sonst bleibt der Rest auf dem Handy und geht von selbst raus.</summary>
    internal static async Task<bool> SendenAsync()
    {
        Protokoll.InPostausgang();
        return await Task.Run(LeerenAsync) == Zustellung.Angekommen;
    }

    /// <summary>Laufendes Protokoll und wartende Berichte zusammen.</summary>
    internal static long Bytes()
    {
        try { return Protokoll.Groesse() + Ausgang.Bytes(); }
        catch (Exception e) { Debug.WriteLine(e); return 0; }
    }

    internal static void AllesLoeschen()
    {
        Protokoll.Loesche();
        try { Ausgang.LoescheAlles(); }
        catch (Exception e) { Debug.WriteLine(e); }
    }

    private static async Task<Zustellung> LeerenAsync()
    {
        var ergebnis = await Ausgang.LeerenAsync(SchickenAsync);
        if (ergebnis == Zustellung.KeinNetz) SpaeterNochmal();
        else _pause = ErstePause;
        return ergebnis;
    }

    private static void SpaeterNochmal()
    {
        if (Interlocked.Exchange(ref _wiederholungGeplant, 1) == 1) return;
        var pause = _pause;
        _pause = pause * 2 < LaengstePause ? pause * 2 : LaengstePause;
        _ = Task.Run(async () =>
        {
            await Task.Delay(pause);
            Interlocked.Exchange(ref _wiederholungGeplant, 0);
            Anstossen();
        });
    }

    private static async Task<Zustellung> SchickenAsync(string art, string text)
    {
        try
        {
            var rumpf = new
            {
                art,
                geraet = Protokoll.Kopf(),
                platform = DeviceInfo.Current.Platform.ToString(),
                version = AppInfo.Current.VersionString,
                build = AppInfo.Current.BuildString,
                email = Auth.Email,
                log = text,
            };
            using var anfrage = new HttpRequestMessage(HttpMethod.Post, AppConfig.ApiBase + "/navi/applog.json")
            { Content = new StringContent(JsonSerializer.Serialize(rumpf), Encoding.UTF8, "application/json") };
            var token = Auth.Token;
            if (!string.IsNullOrEmpty(token)) anfrage.Headers.Add("Authorization", "Token " + token);

            // 25 s Grundzeit und 1 s je 5.000 Zeichen: Mit festen 25 s käme ein volles Protokoll (512 KB) erst ab
            // etwa 170 kbit/s an, im schwachen Netz also nie.
            using var grenze = new CancellationTokenSource(TimeSpan.FromSeconds(25 + text.Length / 5000));
            using var antwort = await _http.SendAsync(anfrage, grenze.Token);
            if (antwort.IsSuccessStatusCode) return Zustellung.Angekommen;
            int status = (int)antwort.StatusCode;
            return status == 429 || status >= 500 ? Zustellung.KeinNetz : Zustellung.Abgelehnt;
        }
        catch (Exception e) { Debug.WriteLine(e); return Zustellung.KeinNetz; }
    }
}
