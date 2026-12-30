using CoreLocation;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;

namespace WalkHop;

/// <summary>Kompass auf dem <see cref="StandortFaden"/>. MAUIs <c>Compass.Default</c> legt bei jedem Start einen neuen
/// CLLocationManager auf dem Hauptfaden an; hier gibt es genau einen, er wird nur an- und ausgeschaltet.
/// <see cref="ReadingChanged"/> kommt vom Standort-Faden: Oberfläche nur über <c>MainThread</c> anfassen.</summary>
internal sealed class KompassIos : ICompass
{
    private CLLocationManager? _mgr;   // nur auf dem StandortFaden
    private bool _laeuft;              // nur auf dem StandortFaden
    private volatile bool _an;         // gewünschter Zustand
    private volatile bool _vorhanden = true;

    public event EventHandler<CompassChangedEventArgs>? ReadingChanged;

    /// <summary>Gilt als vorhanden, bis der erste Start das Gegenteil feststellt.</summary>
    public bool IsSupported => _vorhanden;
    public bool IsMonitoring => _an;

    public void Start(SensorSpeed sensorSpeed) => Start(sensorSpeed, true);

    public void Start(SensorSpeed sensorSpeed, bool applyLowPassFilter)
    {
        if (!_vorhanden) throw new FeatureNotSupportedException();
        if (_an) return;
        _an = true;
        StandortFaden.Ausfuehren("Kompass an", Abgleichen);
    }

    public void Stop()
    {
        if (!_an) return;
        _an = false;
        StandortFaden.Ausfuehren("Kompass aus", Abgleichen);
    }

    // Stellt den Sensor auf den zuletzt gewünschten Zustand. Beim Seitenwechsel folgen Stop und Start dicht aufeinander.
    private void Abgleichen()
    {
        if (_an == _laeuft) return;
        if (!_an)
        {
            _mgr?.StopUpdatingHeading();
            _laeuft = false;
            return;
        }
        if (!CLLocationManager.HeadingAvailable)
        {
            _vorhanden = false;
            _an = false;
            Meldung.Notiz("KOMPASS", "Gerät hat keinen Kompass-Sensor");
            return;
        }
        if (_mgr == null)
        {
            _mgr = new CLLocationManager { HeadingFilter = 2 };   // Grad, wie SensorSpeed.UI
            _mgr.UpdatedHeading += (_, e) =>
            {
                try { ReadingChanged?.Invoke(this, new CompassChangedEventArgs(new CompassData(e.NewHeading.MagneticHeading))); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            };
        }
        _mgr.StartUpdatingHeading();
        _laeuft = true;
    }
}
