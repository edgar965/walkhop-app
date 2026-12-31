namespace WalkHop;

/// <summary>Aufträge an den Hauptfaden mit <see cref="Sicherheitsnetz"/> darunter. Statt
/// <c>MainThread.BeginInvokeOnMainThread</c> und <c>DispatchDelayed</c> verwenden: Auf dem iPhone beendet ein Fehler darin die App.</summary>
internal static class Hauptfaden
{
    /// <summary>Sofort, wenn der Aufrufer schon auf dem Hauptfaden ist; sonst, sobald der frei ist.</summary>
    internal static void Tun(Action arbeit)
        => MainThread.BeginInvokeOnMainThread(() => Sicherheitsnetz.Geschuetzt(arbeit));

    internal static void Spaeter(this IDispatcher dispatcher, TimeSpan wartezeit, Action arbeit)
        => dispatcher.DispatchDelayed(wartezeit, () => Sicherheitsnetz.Geschuetzt(arbeit));
}
