using Android.OS;
using Android.Views;
using Rect = Android.Graphics.Rect;
using View = Android.Views.View;

namespace WalkHop;

/// <summary>Nennt der <see cref="Bedienung"/>, worauf der Finger auf Android liegt. Android sagt das nicht vorab, darum
/// die Suche im Ansichtenbaum, nur beim Aufsetzen. Meldungsfenster sind eigene Fenster und fehlen hier.</summary>
internal static class Beruehrung
{
    internal static void Mitschreiben(MotionEvent? e, View? wurzel)
    {
        if (e?.ActionMasked != MotionEventActions.Down || wurzel == null) return;
        try
        {
            string ziel = Name(wurzel, (int)e.GetX(), (int)e.GetY()) ?? "nichts Benanntes";
            Bedienung.Beruehrt(ziel, SystemClock.UptimeMillis() - e.EventTime);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    // Oberstes benanntes Element an der Stelle: Kennung (AutomationId) oder Knopftext.
    private static string? Name(View v, int x, int y)
    {
        using var flaeche = new Rect();
        if (v.Visibility != ViewStates.Visible || !v.GetGlobalVisibleRect(flaeche) || !flaeche.Contains(x, y)) return null;
        if (v is ViewGroup g)
            for (int i = g.ChildCount - 1; i >= 0; i--)
                if (g.GetChildAt(i) is { } kind && Name(kind, x, y) is { } gefunden) return gefunden;
        if (v.ContentDescription is { Length: > 0 } kennung) return kennung[(kennung.LastIndexOf('/') + 1)..];
        return v is Android.Widget.Button { Text: { Length: > 0 } text } ? $"„{text}“" : null;
    }
}
