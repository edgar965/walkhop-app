using Mapsui;
using Mapsui.UI.Maui;
using Microsoft.Maui.Dispatching;
using SkiaSharp.Views.Maui.Controls;

namespace WalkHop;

/// <summary>Hält eine Karte am Zeichnen und protokolliert, wenn sie einfriert.
///
/// Mapsui 4.1.8 merkt sich eine angeforderte Zeichnung (<c>_invalidated</c>) und fordert keine weitere an, bis
/// sie gelaufen ist. Geht eine verloren (iOS zeichnet im Hintergrund und bei verdeckter Seite nicht), bleibt
/// das letzte Bild stehen: Ziehen, Zoomen und Kompass ändern nur noch den unsichtbaren Zustand.
/// <see cref="MapControl.ForceUpdate"/> fordert unabhängig von dieser Sperre an und löst sie damit.
///
/// Stand 28.12.2026: aus dem Mapsui-Quelltext und Edgars Beschreibung (Build 40) abgeleitet, nicht auf dem
/// iPhone nachgestellt. Ob es das war, zeigen die [KARTE]-Zeilen im Protokoll.</summary>
internal sealed class KartenWaechter
{
    private const int MeldenNachVersuchen = 5;
    private const long SendePauseMs = 10 * 60 * 1000;
    private static bool _sendenOffen;
    private static long _letztesSendenMs = -SendePauseMs;
    private static readonly List<KartenWaechter> _alle = new();

    private readonly MapControl _karte;
    private readonly string _name;
    private readonly IDispatcherTimer _uhr;
    private bool _sichtbar;
    private long _bilder, _bilderZuletzt;
    private int _beruehrungen, _versuche;
    private Viewport _gezeichnet;      // Ausschnitt des letzten wirklich gezeichneten Bildes
    private bool _warteAufErstesBild;

    /// <summary>Im Konstruktor der Seite anlegen, nach <c>InitializeComponent</c>. Lebt so lange wie die Seite.</summary>
    public KartenWaechter(MapControl karte, string name)
    {
        _karte = karte;
        _name = name;
        // Mapsui hat sich zuerst angemeldet: Hier ist das Bild schon gezeichnet.
        if (karte.Content is SKGLView gl) gl.PaintSurface += (_, _) => BildGezeichnet();
        else if (karte.Content is SKCanvasView cpu) cpu.PaintSurface += (_, _) => BildGezeichnet();
        karte.TouchStarted += (_, _) => _beruehrungen++;
        _uhr = karte.Dispatcher.CreateTimer();
        _uhr.Interval = TimeSpan.FromSeconds(1);
        _uhr.Tick += (_, _) => Pruefen();
        _alle.Add(this);
    }

    /// <summary>Seite erscheint: neu zeichnen und ab jetzt überwachen.</summary>
    public void Start()
    {
        _sichtbar = true;
        Wecken();
    }

    /// <summary>Seite verschwindet.</summary>
    public void Stopp()
    {
        _sichtbar = false;
        _uhr.Stop();
    }

    /// <summary>App im Hintergrund: keine Zeichnungen anfordern, sie gingen verloren.</summary>
    public static void AppImHintergrund()
    {
        foreach (var w in _alle) { w._uhr.Stop(); w._karte.StopUpdates(); }
    }

    /// <summary>App wieder vorn. Mehrfacher Aufruf ist harmlos.</summary>
    public static void AppImVordergrund()
    {
        foreach (var w in _alle)
        {
            w._karte.StartUpdates();
            if (w._sichtbar) w.Wecken();
        }
        if (_sendenOffen) ProtokollSenden();   // vorhin kein Netz oder zu früh
    }

    /// <summary>Hält einen Tipp auf einen Kartenknopf fest, samt Zustand der Karte.</summary>
    public void Befehl(string text) => Notiz(text);

    private void Wecken()
    {
        _versuche = 0;
        _bilderZuletzt = _bilder;
        _warteAufErstesBild = true;
        _karte.ClearTouchState();   // Finger, deren Ende iOS nicht gemeldet hat, sperren sonst Ziehen und Zoomen
        _karte.ForceUpdate();
        _uhr.Start();
    }

    private void BildGezeichnet()
    {
        _bilder++;
        _gezeichnet = _karte.Map.Navigator.Viewport;
    }

    // Eingefroren heißt: seit einer Sekunde kein Bild, obwohl der Ausschnitt nicht mehr der gezeichnete ist.
    private void Pruefen()
    {
        bool neuesBild = _bilder != _bilderZuletzt;
        _bilderZuletzt = _bilder;
        if (neuesBild)
        {
            if (_versuche > 0)
            {
                Notiz($"zeichnet wieder nach {_versuche} Versuch(en)");
                if (!_warteAufErstesBild) ProtokollSenden();   // langsamer Start ist kein Einfrieren
            }
            _versuche = 0;
            _warteAufErstesBild = false;
            return;
        }
        if (!_warteAufErstesBild && _karte.Map.Navigator.Viewport == _gezeichnet) return;   // nichts zu zeichnen

        _versuche++;
        if (_versuche == 1) Notiz(_warteAufErstesBild ? "noch kein Bild, fordere eins an" : "eingefroren, fordere neues Bild an");
        else if (_versuche == MeldenNachVersuchen) { Notiz("bleibt eingefroren"); ProtokollSenden(); }
        _karte.ForceUpdate();
    }

    /// <summary>Schickt das Protokoll nach einem Einfrieren von selbst (Edgar, 28.12.2026), höchstens alle zehn
    /// Minuten. Ohne Netz bleibt es gespeichert und geht bei der nächsten Rückkehr in die App raus.</summary>
    private static async void ProtokollSenden()
    {
        _sendenOffen = true;
        if (Environment.TickCount64 - _letztesSendenMs < SendePauseMs) return;
        _letztesSendenMs = Environment.TickCount64;
        try { if (await Protokoll.AnServerSendenAsync()) _sendenOffen = false; }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void Notiz(string text)
    {
        var v = _karte.Map.Navigator.Viewport;
        Meldung.Notiz("KARTE", $"{_name}: {text} · Bilder {_bilder}, Berührungen {_beruehrungen}, " +
                               $"Auflösung {v.Resolution:F1}, Drehung {v.Rotation:F0}°");
    }
}
