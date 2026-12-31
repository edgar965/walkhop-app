using System.Globalization;

namespace WalkHop;

/// <summary>Gruppengröße im Tab „Gruppe“. Ohne Gruppe gilt sie für die nächste, die dieses Handy erstellt; in einer Gruppe
/// zeigt sie den Wert vom Server, und nur der Ersteller kann ihn ändern.</summary>
public partial class GruppenGroesse : VerticalStackLayout
{
    public GruppenGroesse()
    {
        InitializeComponent();
        Loaded += (_, _) => { Abmelden(); GruppenSpur.Geaendert += Anzeigen; GruppeLive.Geaendert += GruppeGeaendert; Lokalisierung.Instanz.Geaendert += Anzeigen; Anzeigen(); };
        Unloaded += (_, _) => Abmelden();
    }

    // Null: unbekannt, weil der Stand noch nicht geladen ist oder der Server die Größe nicht kennt.
    private static int? Groesse => GruppeLive.Aktiv ? GruppenSpur.Stand?.Groesse : Einst.GruppenGroesse;

    private void Abmelden()
    {
        GruppenSpur.Geaendert -= Anzeigen;
        GruppeLive.Geaendert -= GruppeGeaendert;
        Lokalisierung.Instanz.Geaendert -= Anzeigen;
    }

    // GruppeLive.Geaendert kann von jedem Faden kommen.
    private void GruppeGeaendert() => Hauptfaden.Tun(Anzeigen);

    private void Anzeigen()
    {
        int? groesse = Groesse;
        IsVisible = groesse != null;
        if (groesse != null) GroesseLabel.Text = L.T("einst_gruppe_groesse", groesse);
        AendernBtn.IsVisible = !GruppeLive.Aktiv || GruppenSpur.Stand?.Ersteller == true;
    }

    private async void OnAendern(object? sender, EventArgs e)
    {
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        string code = GruppeLive.Code;
        string eingabe = await seite.DisplayPromptAsync(L.T("gruppe_groesse_aendern"),
            L.T("gruppe_groesse_msg", GruppenSpur.MinMitglieder, GruppenSpur.MaxMitglieder), L.T("ok"), L.T("abbrechen"), null,
            maxLength: 2, keyboard: Keyboard.Numeric, initialValue: Groesse?.ToString(CultureInfo.InvariantCulture) ?? "");
        if (!int.TryParse(eingabe, NumberStyles.None, CultureInfo.InvariantCulture, out int groesse)) return;   // abgebrochen oder leer
        if (GruppeLive.Code != code) return;   // inzwischen beigetreten oder verlassen
        groesse = Math.Clamp(groesse, GruppenSpur.MinMitglieder, GruppenSpur.MaxMitglieder);
        if (!GruppeLive.Aktiv) Einst.GruppenGroesse = groesse;
        else if (!await GruppenSpur.GroesseSetzenAsync(groesse))
            await seite.DisplayAlertAsync(L.T("fehler_titel"), L.T("spur_kein_netz"), L.T("ok"));
        Anzeigen();
    }
}
