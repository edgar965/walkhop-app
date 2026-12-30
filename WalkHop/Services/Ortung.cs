using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;

namespace WalkHop;

/// <summary>Einziger Zugang der App zu Standort, Standort-Erlaubnis und Kompass. Seiten und Services rufen NIE direkt
/// MAUIs <c>Geolocation</c>, <c>Compass</c> oder <c>Permissions.LocationWhenInUse</c> auf: Auf iOS fragen die den
/// Standortdienst synchron auf dem Hauptfaden, und iOS beendet die App, wenn er nicht antwortet (7 Abstürze am 30.12.2026,
/// Einzelheiten in <c>Platforms/iOS/StandortFaden.cs</c>). Android und Windows laufen weiter über MAUI.</summary>
internal static class Ortung
{
#if IOS
    internal static ICompass Kompass { get; } = new KompassIos();
    internal static Task<PermissionStatus> ErlaubnisAsync() => HintergrundStandort.ErlaubnisAsync();
    internal static Task<PermissionStatus> AnfragenAsync() => HintergrundStandort.AnfragenAsync();
    internal static Task<Location?> LetzterAsync() => HintergrundStandort.LetzterAsync();
    internal static Task<Location?> HolenAsync(TimeSpan frist) => HintergrundStandort.HolenAsync(frist);
#else
    internal static ICompass Kompass => Compass.Default;
    internal static Task<PermissionStatus> ErlaubnisAsync() => Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
    internal static Task<PermissionStatus> AnfragenAsync() => Permissions.RequestAsync<Permissions.LocationWhenInUse>();
    internal static Task<Location?> LetzterAsync() => Geolocation.Default.GetLastKnownLocationAsync();
    // Medium statt Best: Best erzwingt faktisch GPS-only (drinnen lange kein Fix), Medium nutzt den Netzwerk-Standort mit.
    internal static Task<Location?> HolenAsync(TimeSpan frist) =>
        Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, frist));
#endif
}
