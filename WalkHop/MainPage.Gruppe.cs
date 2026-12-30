using Mapsui;
using Mapsui.Layers;

namespace WalkHop;

public partial class MainPage
{
    // ---- Gruppen-Position (Live-Standort teilen) ---------------------------
    // Beitreten/Verlassen/Teilen sitzt jetzt in Einstellungen → Tab „Gruppe" (kein Karten-Knopf mehr).
    // Diese Seite gleicht den aktiven Code beim Erscheinen mit den Einstellungen ab (OnAppearing),
    // pollt die Mitglieder-Positionen und zeichnet sie als Marker; die eigene Position sendet die
    // GPS-Schleife (MainPage.Gps.cs).
    // Beitritt über einen Link oder vom Ersteller entfernt, während diese Seite offen ist.
    private void GruppeGewechselt() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (!_seiteLebt || _gruppeCode == GruppeLive.Code) return;
        _gruppeCode = GruppeLive.Code;
        GruppeIconAktualisieren();
        if (_gruppeCode.Length > 0) GruppeStart(); else GruppeStop();
        GruppeLive.Pausieren();   // Beitreten startet auch den gemeinsamen Abruf; hier läuft der eigene
    });

    // Ohne Karten-Knopf: bei inaktiver Gruppe nur die Mitglieder-Marker entfernen.
    private void GruppeIconAktualisieren()
    {
        if (_gruppeCode.Length > 0) return;
        _gruppeLayer.Features = new List<IFeature>();
        _gruppeLayer.DataHasChanged();
        _map.RefreshGraphics();
    }

    private void GruppeStart()
    {
        if (_gruppeTimer == null)
        {
            _gruppeTimer = Dispatcher.CreateTimer();
            _gruppeTimer.Interval = TimeSpan.FromSeconds(5);   // Mitglieder-Positionen alle 5 s nachladen
            _gruppeTimer.IsRepeating = true;
            _gruppeTimer.Tick += (_, __) => _ = GruppeAktualisieren();
        }
        _gruppeTimer.Stop();
        _gruppeTimer.Start();
        _ = GruppeAktualisieren();   // sofort einmal laden
    }

    private void GruppeStop() => _gruppeTimer?.Stop();   // Code bleibt erhalten (Fortsetzung bei OnAppearing)

    private async Task GruppeAktualisieren()
    {
        if (_gruppeCode.Length == 0) return;
        _ = GruppenSpur.LesenAsync();   // drosselt sich selbst auf einmal je Minute
        var mitglieder = await GruppeService.HoleAsync(_gruppeCode);
        if (!_seiteLebt || _gruppeCode.Length == 0) return;   // Seite verlassen / Gruppe zwischenzeitlich verlassen
        GruppeZeichnen(mitglieder);
    }

    // Mitglieder mit ihrem letzten Weg zeichnen; mich selbst (eigener Beam) auslassen.
    private void GruppeZeichnen(List<GruppenMitglied> mitglieder)
    {
        _gruppeLayer.Features = SpurZeichner.Gruppe(mitglieder);
        _gruppeLayer.DataHasChanged();
        _map.RefreshGraphics();
    }
}
