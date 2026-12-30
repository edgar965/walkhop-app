using Microsoft.Maui.ApplicationModel;

namespace WalkHop;

/// <summary>Bemerkt, wenn der Hauptfaden steht und die App auf nichts mehr reagiert, und meldet das noch während des
/// Hängers an den Server.
///
/// Warum ein eigener Faden: Alles auf dem Hauptfaden (auch <see cref="KartenWaechter"/>) steht mit. Die Berichte von iOS
/// kommen erst beim nächsten Start und nur, wenn iOS die App beendet hat (30.12.2026: „Die App hängt schon wieder“,
/// auf dem Server war bis zum Neustart nichts zu sehen).
///
/// Grenze: Solange der Hauptfaden steht, holt die App keine Berührungen ab. Android stellt sie danach zu, dann stehen sie
/// mit ihrer Verspätung im Protokoll (<see cref="Bedienung"/>).</summary>
internal static class HaengerWache
{
    private const int TaktMs = 1_000;

    private static readonly ManualResetEventSlim _vorn = new(true);
    private static int _gestartet;
    private static long _antwortMs;   // 0 = der letzte Ruf ist noch offen

    /// <summary>So früh wie möglich aufrufen: Die meisten Abstürze lagen im Start, vor dem ersten Bild.</summary>
    internal static void Starten()
    {
        if (Interlocked.Exchange(ref _gestartet, 1) == 1) return;
        new Thread(Schleife) { IsBackground = true, Name = "HaengerWache" }.Start();
    }

    internal static void AppImVordergrund() => _vorn.Set();

    /// <summary>Hält die Wache an, sobald der Hauptfaden noch einmal geantwortet hat. Bleibt er beim Wechsel in den
    /// Hintergrund stehen, läuft sie also weiter und meldet das.</summary>
    internal static void AppImHintergrund() => _vorn.Reset();

    private static void Schleife()
    {
        var messer = new HaengerMesser(Environment.TickCount64);
        Rufen();
        while (true)
        {
            Thread.Sleep(TaktMs);
            try
            {
                long antwort = Interlocked.Exchange(ref _antwortMs, 0);
                var (art, ms) = messer.Takt(Environment.TickCount64, antwort == 0 ? null : antwort);
                Melden(art, ms);
                if (antwort == 0) continue;
                if (!_vorn.IsSet)
                {
                    _vorn.Wait();
                    messer = new HaengerMesser(Environment.TickCount64);
                }
                Rufen();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
    }

    private static void Rufen()
    {
#if IOS
        using var pool = new Foundation.NSAutoreleasePool();   // der Faden endet nie, sonst sammelt sich hier etwas an
#endif
        try { MainThread.BeginInvokeOnMainThread(() => Interlocked.Exchange(ref _antwortMs, Environment.TickCount64)); }
        catch (Exception ex)
        {
            // Windows kennt den Hauptfaden erst, wenn das Fenster steht.
            System.Diagnostics.Debug.WriteLine(ex);
            Interlocked.Exchange(ref _antwortMs, Environment.TickCount64);
        }
    }

    private static void Melden(Stillstand art, long ms)
    {
        if (art == Stillstand.Keiner) return;
        string s = (ms / 1000.0).ToString("F0");
        Meldung.Notiz("STILLSTAND", art switch
        {
            Stillstand.Beginnt => $"App reagiert seit {s} s nicht · {Bedienung.Zuletzt()}",
            Stillstand.Dauert => $"App reagiert immer noch nicht, seit {s} s",
            _ => $"App reagiert wieder, Stillstand {s} s",
        });
        // Zwischenstände nur ins Protokoll: Beendet iOS die App, zeigt die letzte Zeile, wie lange sie hing.
        if (art == Stillstand.Beginnt) ProtokollVersand.Sofort();
        else if (art == Stillstand.Vorbei) ProtokollVersand.NachFehler();
    }
}
