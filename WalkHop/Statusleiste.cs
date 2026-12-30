namespace WalkHop;

/// <summary>Oberer Abstand zur Statusleiste. Auf iOS macht das <c>SafeAreaEdges</c>. Auf Android halten wir ihn selbst:
/// MAUI 10.0.110 vergibt ihn dort nach der Lage der Ansicht im Augenblick des Seitenwechsels. Beim zweiten Öffnen einer
/// Seite fehlte er, die Kopfleiste lag unter der Uhrzeit und der Menüknopf nahm keinen Tipp mehr an (30.12.2026).</summary>
public static class Statusleiste
{
    /// <summary>Die Kopfleiste hält dauerhaft Abstand; Größenwechsel (Drehen) rechnet ihn neu.</summary>
    public static void AbstandHalten(Grid leiste)
    {
#if ANDROID
        leiste.SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container, SafeAreaRegions.None, SafeAreaRegions.Container, SafeAreaRegions.None);
        var rand = leiste.Padding;
        void Setzen() => leiste.Padding = new Thickness(rand.Left, rand.Top + Hoehe(), rand.Right, rand.Bottom);
        leiste.Loaded += (_, _) => Setzen();
        leiste.SizeChanged += (_, _) => Setzen();
#endif
    }

    /// <summary>Vollbild: Ohne Kopfleiste hält der Inhalt den Abstand, sonst lägen die Knöpfe unter der Statusleiste.</summary>
    public static void ObenFrei(Grid inhalt, bool vollbild)
    {
#if ANDROID
        inhalt.Padding = new Thickness(0, vollbild ? Hoehe() : 0, 0, 0);
#else
        inhalt.SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container,
            vollbild ? SafeAreaRegions.Container : SafeAreaRegions.None, SafeAreaRegions.Container, SafeAreaRegions.Container);
#endif
    }

#if ANDROID
    private static double Hoehe()
    {
        if (Platform.CurrentActivity?.Window?.DecorView is not { } fenster) return 0;
        int arten = AndroidX.Core.View.WindowInsetsCompat.Type.StatusBars() | AndroidX.Core.View.WindowInsetsCompat.Type.DisplayCutout();
        var raender = AndroidX.Core.View.ViewCompat.GetRootWindowInsets(fenster)?.GetInsets(arten);
        return (raender?.Top ?? 0) / DeviceDisplay.Current.MainDisplayInfo.Density;
    }
#endif
}
