using System.Text;
using Foundation;
using MetricKit;

namespace WalkHop;

/// <summary>Nimmt die Absturzberichte entgegen, die iOS selbst schreibt (MetricKit), und legt sie in den
/// Postausgang. Damit kommen auch Abstürze an, die in .NET keine Ausnahme sind (Grafik, Speicher, von iOS
/// beendet): Der Handler in <see cref="Protokoll"/> sieht sie nicht, am 29.12.2026 stand von zwei gemeldeten
/// Abstürzen nichts im Protokoll.
///
/// iOS übergibt die Berichte ab iOS 15 beim nächsten Start (Apple, MXMetricManager), ohne Fenster und ohne
/// Eingabe. Das Fenster mit E-Mail und Kommentar gehört zu TestFlight; dessen Berichte gehen an Apple.
/// Im Simulator liefert MetricKit nichts, prüfen lässt sich das nur auf dem Gerät.
///
/// Die Aufrufliste enthält nur Adressen. Lesbar wird sie mit der dSYM desselben Builds (Artefakt
/// „walkhop-dsym“ in ios.yml).</summary>
internal sealed class AbsturzMelder : NSObject, IMXMetricManagerSubscriber
{
    private static AbsturzMelder? _melder;   // hält das Objekt am Leben, MetricKit tut das nicht

    public static void Registrieren()
    {
        if (_melder != null) return;
        try
        {
            _melder = new AbsturzMelder();
            MXMetricManager.SharedManager.Add(_melder);
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }

    /// <summary>Kommt auf einem Hintergrundfaden.</summary>
    [Export("didReceiveDiagnosticPayloads:")]
    public void DidReceiveDiagnosticPayloads(MXDiagnosticPayload[] payloads)
    {
        foreach (var bericht in payloads)
        {
            try
            {
                var abstuerze = bericht.CrashDiagnostics ?? [];
                var haenger = bericht.HangDiagnostics ?? [];
                if (abstuerze.Length == 0 && haenger.Length == 0) continue;   // nur CPU- oder Plattenlast

                var text = new StringBuilder();
                text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [IOS-BERICHT] Abstürze {abstuerze.Length}, Hänger {haenger.Length}, " +
                                $"Zeitraum {bericht.TimeStampBegin} bis {bericht.TimeStampEnd}");
                foreach (var a in abstuerze)
                    text.AppendLine($"[CRASH] App {a.ApplicationVersion}, Signal {a.Signal}, Ausnahme {a.ExceptionType}/{a.ExceptionCode}, " +
                                    $"Grund: {a.TerminationReason ?? "–"}");
                text.AppendLine(NSString.FromData(bericht.JsonRepresentation, NSStringEncoding.UTF8)?.ToString());
                ProtokollVersand.AbsturzAblegen(text.ToString());
            }
            catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
        }
    }
}
