namespace WalkHop;

/// <summary>Kopfleiste aller Seiten: Name der Seite links, Menüknopf in der Mitte.</summary>
public partial class Kopfleiste : Grid
{
    public static readonly BindableProperty TitelProperty =
        BindableProperty.Create(nameof(Titel), typeof(string), typeof(Kopfleiste), "");

    public string Titel
    {
        get => (string)GetValue(TitelProperty);
        set => SetValue(TitelProperty, value);
    }

    public Kopfleiste()
    {
        InitializeComponent();
        Statusleiste.AbstandHalten(this);
    }

    private void OnMenue(object? sender, EventArgs e) => Shell.Current.FlyoutIsPresented = true;
}
