using CoreFoundation;
using Foundation;

namespace WalkHop;

/// <summary>Eigener Faden mit Runloop für ALLES, was CoreLocation anfasst (Standort, Erlaubnis, Kompass).
///
/// Warum: CoreLocation fragt den iOS-Standortdienst synchron. Antwortet der nicht, steht der aufrufende Faden – war es
/// der Hauptfaden, beendet iOS die App (Watchdog 0x8BADF00D). Am 30.12.2026 alle sieben Absturzberichte des Tages: Hauptfaden in
/// CoreLocation, 0,57–0,86 s eigene Rechenzeit bei 10–20 s Wartezeit (Ablage: _wegwerf/stapel30.txt).
/// Darum: CLLocationManager nie auf dem Hauptfaden anlegen oder abfragen, auch nicht über MAUI
/// (<c>Geolocation</c>, <c>Compass</c>, <c>Permissions.Location…</c>). Zugang für die Seiten: <see cref="Ortung"/>.
///
/// Ein CLLocationManager meldet sich auf dem Faden, auf dem er angelegt wurde; der braucht eine laufende Runloop.</summary>
internal static class StandortFaden
{
    private static readonly TaskCompletionSource<(NSRunLoop ns, CFRunLoop cf)> _bereit = new();
    private static int _gestartet;

    /// <summary>Reiht Arbeit ein und kehrt sofort zurück. Nie werfend.</summary>
    internal static void Ausfuehren(string was, Action arbeit)
    {
        if (Interlocked.Exchange(ref _gestartet, 1) == 0)
            new Thread(Schleife) { IsBackground = true, Name = "Standort" }.Start();
        _ = EinreihenAsync(was, arbeit);
    }

    /// <summary>Wie <see cref="Ausfuehren"/>, mit Ergebnis. Der Aufrufer wartet nur per await.</summary>
    internal static Task<T> HolenAsync<T>(string was, Func<T> arbeit)
    {
        var erg = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Ausfuehren(was, () =>
        {
            try { erg.TrySetResult(arbeit()); }
            catch (Exception ex) { erg.TrySetException(ex); }
        });
        return erg.Task;
    }

    private static async Task EinreihenAsync(string was, Action arbeit)
    {
        var (ns, cf) = await _bereit.Task.ConfigureAwait(false);
        ns.Perform(() => Gemessen(was, arbeit));
        cf.WakeUp();   // Perform allein weckt eine wartende Runloop nicht
    }

    private static void Gemessen(string was, Action arbeit)
    {
        long ab = Environment.TickCount64;
        try { arbeit(); }
        catch (Exception ex) { Meldung.Notiz("ORTUNG", $"{was}: {ex.GetType().Name} {ex.Message}"); }
        long ms = Environment.TickCount64 - ab;
        // Belegt im Protokoll, wann der iOS-Standortdienst hängt. Früher war das der Absturz.
        if (ms > 1000) Meldung.Notiz("ORTUNG", $"{was}: iOS-Standortdienst brauchte {ms} ms");
    }

    private static void Schleife()
    {
        var loop = NSRunLoop.Current;
        // Ohne Quelle kehrt RunUntil sofort zurück und die Schleife liefe leer.
        loop.AddTimer(NSTimer.CreateRepeatingTimer(3600, _ => { }), NSRunLoopMode.Default);
        _bereit.SetResult((loop, CFRunLoop.Current));
        while (true)
        {
            try
            {
                using var pool = new NSAutoreleasePool();
                loop.RunUntil(NSDate.FromTimeIntervalSinceNow(60));
            }
            catch (Exception ex)
            {
                Meldung.Notiz("ORTUNG", $"Runloop: {ex.GetType().Name} {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
