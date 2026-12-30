namespace WalkHop;

/// <summary>Zeile „Du teilst deinen Weg mit …“ mit Pause/Weiter. Sichtbar, solange eine Gruppe aktiv ist; im Vollbild nicht.</summary>
public partial class TeilHinweis : Grid
{
    private bool _vollbild;

    public TeilHinweis()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            GruppeLive.Geaendert -= Anzeigen;
            GruppeLive.Geaendert += Anzeigen;
            GruppenSpur.Geaendert -= Anzeigen;
            GruppenSpur.Geaendert += Anzeigen;
            Anzeigen();
        };
        Unloaded += (_, _) =>
        {
            GruppeLive.Geaendert -= Anzeigen;
            GruppenSpur.Geaendert -= Anzeigen;
        };
    }

    public bool Vollbild
    {
        set { _vollbild = value; Anzeigen(); }
    }

    /// <summary>Zustand neu lesen; auch nach einem Sprachwechsel, darum rufen die Seiten es beim Erscheinen auf.</summary>
    public void Anzeigen()
    {
        IsVisible = GruppeLive.Aktiv && !_vollbild;
        if (!GruppeLive.Aktiv) return;
        string gruppe = GruppeLive.Name.Length > 0 ? GruppeLive.Name : GruppeLive.Titel;
        Text.Text = L.T(GruppenSpur.Pausiert ? "teil_pausiert" : GruppenSpur.Zugestimmt ? "teil_weg" : "teil_standort", gruppe);
        Knopf.Text = L.T(GruppenSpur.Pausiert ? "teil_weiter" : "teil_pause");
    }

    private void OnPause(object? sender, EventArgs e) => GruppenSpur.Pausiert = !GruppenSpur.Pausiert;
}
