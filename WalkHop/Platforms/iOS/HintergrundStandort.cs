using CoreLocation;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;

namespace WalkHop;

/// <summary>Der EINE Standort-Empfänger der App auf iOS: ein <see cref="CLLocationManager"/>, der ab App-Start bis
/// App-Ende läuft – auch im HINTERGRUND (Bildschirm gesperrt / Handy in der Tasche). Jeder Fix wird sofort über
/// <see cref="GpsSpeicher"/> gespeichert und geht an alle, die auf den nächsten warten (<see cref="HolenAsync"/>).
///
/// Hintergrund: MAUIs <c>Geolocation</c> setzt <c>AllowsBackgroundLocationUpdates</c> NICHT. Ohne das (und ohne
/// <c>UIBackgroundModes=location</c> in der Info.plist) suspendiert iOS die App im Hintergrund → das GPS steht und eine
/// laufende Navigation „bricht ab". „When In Use" reicht, sofern im Vordergrund gestartet (blaue Statusleiste = Pflicht).
///
/// Der Manager lebt nur auf dem <see cref="StandortFaden"/> (Grund und Messwerte dort). Zugang für die Seiten:
/// <see cref="Ortung"/>. MAUIs <c>GetLocationAsync</c> legte zudem für jeden einzelnen Fix einen neuen Manager an.</summary>
internal static class HintergrundStandort
{
    private static CLLocationManager? _mgr;                                      // nur auf dem StandortFaden
    private static readonly List<TaskCompletionSource<PermissionStatus>> _anfragen = new();   // nur auf dem StandortFaden
    private static readonly TaskCompletionSource _erlaubnisGelesen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static volatile PermissionStatus _erlaubnis = PermissionStatus.Unknown;
    private static volatile Location? _letzter;
    private static TaskCompletionSource<Location> _naechster = NeuesWarten();
    private static int _gestartet;

    /// <summary>Schaltet den Dauer-Empfang ein; kehrt sofort zurück, weitere Aufrufe tun nichts.</summary>
    internal static void Starten()
    {
        if (Interlocked.Exchange(ref _gestartet, 1) == 1) return;
        StandortFaden.Ausfuehren("Dauer-GPS starten", () =>
        {
            try
            {
                var m = Manager();
                m.RequestWhenInUseAuthorization();   // ohne Wirkung, wenn schon entschieden
                m.StartUpdatingLocation();
                Meldung.Notiz("HGRUND", "Dauer-GPS aktiv (app-weit, Hintergrund erlaubt, eigener Faden)");
            }
            catch { Interlocked.Exchange(ref _gestartet, 0); throw; }   // der nächste Aufruf versucht es wieder
        });
    }

    /// <summary>Stand der Erlaubnis. Hängt der iOS-Standortdienst, kommt nach 3 s der letzte bekannte Stand.</summary>
    internal static async Task<PermissionStatus> ErlaubnisAsync()
    {
        Starten();
        try { await _erlaubnisGelesen.Task.WaitAsync(TimeSpan.FromSeconds(3)); }
        catch (TimeoutException) { }
        return _erlaubnis;
    }

    /// <summary>Fragt den Nutzer, falls er noch nicht entschieden hat, und wartet auf seine Antwort.</summary>
    internal static Task<PermissionStatus> AnfragenAsync()
    {
        Starten();
        var antwort = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        StandortFaden.Ausfuehren("Standort-Erlaubnis anfragen", () =>
        {
            try
            {
                var m = Manager();
                ErlaubnisLesen(m);
                if (_erlaubnis != PermissionStatus.Unknown) { antwort.TrySetResult(_erlaubnis); return; }
                _anfragen.Add(antwort);
                m.RequestWhenInUseAuthorization();
            }
            catch (Exception ex) { antwort.TrySetException(ex); }
        });
        return antwort.Task;
    }

    /// <summary>Zuletzt bekannter Standort oder null; wartet höchstens 3 s.</summary>
    internal static async Task<Location?> LetzterAsync()
    {
        if (_letzter is { } da) return da;
        Starten();
        try
        {
            return await StandortFaden.HolenAsync("Letzter Standort", () => Manager().Location is { } l ? Umwandeln(l) : null)
                .WaitAsync(TimeSpan.FromSeconds(3));
        }
        catch (TimeoutException) { return _letzter; }
    }

    /// <summary>Nächster Fix. Kommt in der Frist keiner (im Stand möglich), der letzte, solange er noch gilt, sonst null.
    /// Ohne Erlaubnis <see cref="PermissionException"/>, wie bei MAUI.</summary>
    internal static async Task<Location?> HolenAsync(TimeSpan frist)
    {
        if (await ErlaubnisAsync() is PermissionStatus.Denied or PermissionStatus.Disabled or PermissionStatus.Restricted)
            throw new PermissionException("Standort nicht erlaubt");
        try { return await Volatile.Read(ref _naechster).Task.WaitAsync(frist); }
        catch (TimeoutException)
        {
            StandortFaden.Ausfuehren("Ortung anstoßen", () => { var m = Manager(); m.StopUpdatingLocation(); m.StartUpdatingLocation(); });
            return _letzter is { } l && GpsFilter.NochGueltig(DateTimeOffset.UtcNow - l.Timestamp) ? l : null;
        }
    }

    private static CLLocationManager Manager()
    {
        if (_mgr != null) return _mgr;
        var m = new CLLocationManager
        {
            DesiredAccuracy = CLLocation.AccuracyBest,
            ActivityType = CLActivityType.Fitness,            // Wandern/Fitness → passendes iOS-Energieprofil
            PausesLocationUpdatesAutomatically = false,       // iOS soll die Updates NICHT selbst pausieren
            AllowsBackgroundLocationUpdates = true,           // der eigentliche Schalter fürs Weiterlaufen im Hintergrund
            ShowsBackgroundLocationIndicator = true,
        };
        m.LocationsUpdated += AufFixe;
        m.DidChangeAuthorization += (_, _) => AufErlaubnis(m);
        ErlaubnisLesen(m);
        return _mgr = m;
    }

    private static void AufFixe(object? sender, CLLocationsUpdatedEventArgs e)
    {
        try
        {
            Location? neu = null;
            foreach (var l in e.Locations)
            {
                if (l.HorizontalAccuracy < 0) continue;   // laut Apple: Koordinate ungültig
                neu = Umwandeln(l);
                GpsSpeicher.Speichere(neu.Latitude, neu.Longitude, l.HorizontalAccuracy, DateTimeOffset.UtcNow);
            }
            if (neu == null) return;
            _letzter = neu;
            Interlocked.Exchange(ref _naechster, NeuesWarten()).TrySetResult(neu);
        }
        catch (Exception ex) { Meldung.Notiz("ORTUNG", $"Fix verarbeiten: {ex.GetType().Name} {ex.Message}"); }
    }

    private static void AufErlaubnis(CLLocationManager m)
    {
        try
        {
            ErlaubnisLesen(m);
            if (_erlaubnis == PermissionStatus.Unknown) return;   // meldet sich auch gleich nach dem Anlegen
            if (_erlaubnis == PermissionStatus.Granted) m.StartUpdatingLocation();
            foreach (var a in _anfragen) a.TrySetResult(_erlaubnis);
            _anfragen.Clear();
        }
        catch (Exception ex) { Meldung.Notiz("ORTUNG", $"Erlaubnis: {ex.GetType().Name} {ex.Message}"); }
    }

    private static void ErlaubnisLesen(CLLocationManager m)
    {
        _erlaubnis = m.AuthorizationStatus switch
        {
            CLAuthorizationStatus.AuthorizedAlways or CLAuthorizationStatus.AuthorizedWhenInUse => PermissionStatus.Granted,
            CLAuthorizationStatus.Denied => CLLocationManager.LocationServicesEnabled ? PermissionStatus.Denied : PermissionStatus.Disabled,
            CLAuthorizationStatus.Restricted => PermissionStatus.Restricted,
            _ => PermissionStatus.Unknown,
        };
        _erlaubnisGelesen.TrySetResult();
    }

    private static Location Umwandeln(CLLocation l) => new(l.Coordinate.Latitude, l.Coordinate.Longitude)
    {
        Accuracy = l.HorizontalAccuracy,
        Altitude = l.VerticalAccuracy > 0 ? l.Altitude : null,
        Timestamp = new DateTimeOffset(DateTime.SpecifyKind((DateTime)l.Timestamp, DateTimeKind.Utc)),
    };

    private static TaskCompletionSource<Location> NeuesWarten() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
