namespace WalkHop;

public static class Bildschirm
{
    /// <summary>Während eines Downloads nötig: Sperrt sich das iPhone, hält iOS die App an und er bricht ab.</summary>
    public static void Wach(bool an)
    {
        try { DeviceDisplay.Current.KeepScreenOn = an; }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }
}
