using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;

namespace WalkHop;

/// <summary>Persistentes, thread-sicheres Ereignis-/Fehler-Protokoll in einer rotierenden Log-Datei
/// (App-Datenverzeichnis – NICHT System-Temp). Fängt zusätzlich unbehandelte Ausnahmen (Crashes) global
/// ab und schreibt sie noch vor dem Absturz weg. Das Senden übernimmt <see cref="ProtokollVersand"/>,
/// Abstürze außerhalb von .NET meldet auf dem iPhone <c>AbsturzMelder</c>. Registriert sich per
/// <see cref="ModuleInitializer"/> selbst bei <see cref="Meldung"/> und den Crash-Handlern – daher bleibt <see cref="Meldung"/> MAUI-frei
/// (diese Datei ist NICHT im Unit-Test-Projekt eingebunden).</summary>
internal static class Protokoll
{
    private static readonly object _sperre = new();
    private const long MaxBytes = 512 * 1024;   // ~0,5 MB; darüber wird die ältere Hälfte verworfen

    private const int LetzteZeilen = 60;        // so viele Zeilen hängen an einem Absturzbericht

    internal static string Pfad => Path.Combine(FileSystem.AppDataDirectory, "walkhop.log");
    private static bool _registriert;

    // [ModuleInitializer] läuft auf Android/FastDev NICHT zuverlässig → zusätzlich explizit aus MauiProgram
    // aufgerufen. Der Guard macht die Registrierung idempotent (kein doppeltes Anhängen der Crash-Handler).
    [ModuleInitializer]
    internal static void Registrieren()
    {
        if (_registriert) return;
        _registriert = true;
        // Jeder über Meldung gemeldete Fehler landet im Protokoll UND wird zeitnah automatisch an den Server gesendet.
        Meldung.Protokollierer = (kontext, ex) =>
        {
            Schreib("FEHLER", ex == null ? kontext : $"{kontext} — {ex.GetType().Name}: {ex.Message}\n{ex}");
            ProtokollVersand.NachFehler();
        };
        Meldung.Notierer = Schreib;

        // Unbehandelte Ausnahmen (Crashes) global abfangen und noch vor dem Absturz wegschreiben; gesendet wird
        // ab dem nächsten Start. Bei der unbeobachteten Task-Ausnahme lebt der Prozess → sofort.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Absturz((e.ExceptionObject as Exception)?.ToString() ?? e.ExceptionObject?.ToString() ?? "Unbekannter Absturz");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        { Schreib("CRASH", "Unbeobachtete Task-Ausnahme:\n" + e.Exception); ProtokollVersand.NachFehler(); e.SetObserved(); };

        // Lag beim Start noch ein NICHT gesendetes Protokoll der Vorsitzung vor, wurde die App vorher hart
        // beendet – Crash ODER iOS-Hintergrund-Kill der laufenden Navigation („Navigation bricht ab", ohne
        // sauberes „beendet"). Genau dieses Log automatisch nachreichen, damit solche Abbrüche ohne Zutun ankommen.
        InPostausgang();
        Schreib("APP", $"Start – {Kopf()}");
        ProtokollVersand.NachStart();
    }

    // Kurzer Geräte-/Versions-Kopf für Startmarke + Upload-Metadaten.
    internal static string Kopf()
    {
        try
        {
            return $"{AppInfo.Current.PackageName} v{AppInfo.Current.VersionString} ({AppInfo.Current.BuildString}) · " +
                   $"{DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} · " +
                   $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}";
        }
        catch { return "Gerät unbekannt"; }
    }

    /// <summary>Schreibt eine Log-Zeile (Zeitstempel + Kategorie + Text). Nie werfend.
    /// Das Anhängen bleibt synchron (billig, und der Crash-Handler muss VOR dem Absturz schreiben); nur die
    /// seltene Rotation (ganze Datei umschreiben) läuft nachgelagert, damit sie den UI-Thread nicht blockiert.</summary>
    internal static void Schreib(string kategorie, string text)
    {
        try
        {
            string zeile = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{kategorie}] {text}\n";
            bool ueberlauf;
            lock (_sperre)
            {
                File.AppendAllText(Pfad, zeile, Encoding.UTF8);
                ueberlauf = new FileInfo(Pfad).Length > MaxBytes;
            }
            if (ueberlauf) Task.Run(RotiereSicher);   // Rotation nicht auf dem (evtl. UI-)Thread
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }   // Logging darf NIE werfen
    }

    private static void RotiereSicher()
    {
        try { lock (_sperre) RotiereWennNoetig(); }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }

    private static void RotiereWennNoetig()
    {
        try
        {
            var fi = new FileInfo(Pfad);
            if (!fi.Exists || fi.Length <= MaxBytes) return;
            var alle = File.ReadAllLines(Pfad);                 // auf die jüngere Hälfte kürzen
            File.WriteAllLines(Pfad, alle.Skip(alle.Length / 2));
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }

    internal static string Lies()
    {
        try { lock (_sperre) return File.Exists(Pfad) ? File.ReadAllText(Pfad, Encoding.UTF8) : ""; }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); return ""; }
    }

    internal static void Loesche()
    {
        try { lock (_sperre) { if (File.Exists(Pfad)) File.Delete(Pfad); } }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }

    internal static long Groesse()
    {
        try { var fi = new FileInfo(Pfad); return fi.Exists ? fi.Length : 0; }
        catch { return 0; }
    }

    /// <summary>Legt das laufende Protokoll in den Postausgang; die nächste Zeile beginnt ein neues.</summary>
    internal static void InPostausgang()
    {
        try { lock (_sperre) { if (Groesse() > 0) ProtokollVersand.ProtokollUebernehmen(Pfad); } }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }

    // Ein Absturz steht im Protokoll UND als eigener Bericht im Postausgang: Das Protokoll wird bei Überlänge
    // gekürzt, der Bericht bleibt, bis der Server ihn hat. Die letzten Zeilen zeigen, was davor geschah.
    private static void Absturz(string text)
    {
        string davor = string.Join('\n', Lies().Split('\n').TakeLast(LetzteZeilen));
        Schreib("CRASH", text);
        ProtokollVersand.AbsturzAblegen(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [CRASH] {Kopf()}\n{text}\n\nLetzte Protokollzeilen:\n{davor}");
    }
}
