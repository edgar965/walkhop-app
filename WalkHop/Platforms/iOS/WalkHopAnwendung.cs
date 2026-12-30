using Foundation;
using UIKit;

namespace WalkHop;

/// <summary>Durch diese Klasse laufen auf iOS alle Berührungen, auch die in Meldungsfenstern. Sie reicht sie
/// unverändert weiter und nennt nur den Beginn jeder Berührung der <see cref="Bedienung"/> – vorher, damit die Zeile
/// auch dann steht, wenn die Berührung die App aufhängt.</summary>
[Register("WalkHopAnwendung")]
public sealed class WalkHopAnwendung : UIApplication
{
    private const int HoechstensEbenen = 8;

    public override void SendEvent(UIEvent uievent)
    {
        try { Mitschreiben(uievent); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        base.SendEvent(uievent);
    }

    private static void Mitschreiben(UIEvent ereignis)
    {
        if (ereignis.Type != UIEventType.Touches || ereignis.AllTouches is not { } finger) return;
        foreach (var f in finger.ToArray<UITouch>())
        {
            if (f.Phase != UITouchPhase.Began) continue;
            if (f.Window?.Class.Name?.Contains("Keyboard") == true) return;   // Eingaben gehen niemanden etwas an
            long verspaetet = (long)((NSProcessInfo.ProcessInfo.SystemUptime - ereignis.Timestamp) * 1000);
            Bedienung.Beruehrt(Name(f.View), verspaetet);
            return;   // der zweite Finger beim Zoomen braucht keine eigene Zeile
        }
    }

    private static string Name(UIView? getroffen)
    {
        if (getroffen == null) return "nichts";
        var v = getroffen;
        for (int i = 0; v != null && i < HoechstensEbenen; i++, v = v.Superview)
        {
            if (!string.IsNullOrEmpty(v.AccessibilityIdentifier)) return v.AccessibilityIdentifier;
            if (v is UIButton { CurrentTitle: { Length: > 0 } titel }) return $"„{titel}“";
        }
        return getroffen.Class.Name ?? "unbekannt";
    }
}
