namespace WalkHop;

/// <summary>Einstellungen → Konto → „Über“: Fassung der App und die Verweise, die Apple und Google verlangen.</summary>
public partial class UeberBereich : Border
{
    public UeberBereich()
    {
        InitializeComponent();
        Anzeigen();
    }

    /// <summary>Setzt die im Code gebauten Texte neu (nach einem Sprachwechsel).</summary>
    public void Anzeigen() =>
        VersionLabel.Text = L.T("version_label", AppInfo.Current.VersionString, AppInfo.Current.BuildString);

    private async void OnSeite(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is string pfad) await Launcher.OpenAsync(AppConfig.ApiBase + pfad);
    }

    private async void OnLizenzen(object? sender, TappedEventArgs e) => await LizenzSeite.OeffnenAsync();
}
