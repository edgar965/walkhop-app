namespace WalkHop;

/// <summary>Einstellungen → Konto: Status, Anmelden, Registrieren, Abmelden und Konto löschen.
/// Fasst seit dem 31.12.2026 die frühere Menüseite „Konto“ und den Reiter „Anmeldung“ zusammen.
///
/// Tarife stehen hier vorerst keine: Es gibt noch keinen In-App-Kauf, und auf einen Kauf außerhalb der App zu
/// verweisen verbietet Apple (3.1.1). Die App startet kostenlos (Edgar, 31.12.2026).</summary>
public partial class KontoBereich : VerticalStackLayout
{
    public KontoBereich()
    {
        InitializeComponent();
    }

    /// <summary>Zeigt sofort den gemerkten Stand und danach den vom Server: Bei schlechtem Netz stand hier sonst
    /// solange „Testkonto“ mit Anmeldefeldern.</summary>
    public async Task LadenAsync()
    {
        Anzeigen();
        NamenSetzen();   // nur hier: nach dem Warten auf den Server stünde sonst Getipptes nicht mehr da
        try { await Auth.AktualisiereAsync(); }
        catch (Exception ex) { Meldung.Fehler("Konto laden", ex); }
        Anzeigen();
    }

    /// <summary>Setzt alle Texte und Knöpfe nach dem Stand in <see cref="Auth"/> (auch nach einem Sprachwechsel).</summary>
    public void Anzeigen()
    {
        bool angemeldet = !Auth.Anonym && !string.IsNullOrEmpty(Auth.Email);
        StatusTitel.Text = L.T(angemeldet ? "konto_titel" : "konto_testkonto");
        StatusZeile.Text = angemeldet ? L.T("konto_status_angemeldet", Auth.Email) : L.T("konto_status_anonym");
        AuthCard.IsVisible = !angemeldet;
        AbmeldenBtn.IsVisible = angemeldet;
        AuthTitel.Text = Auth.Anonym ? L.T("auth_titel_anlegen") : L.T("auth_titel_anmelden");
        // Auch ohne Anmeldung liegen Daten auf dem Server (Protokolle, Tageszähler).
        LoeschenBtn.Text = L.T(angemeldet ? "konto_loeschen" : "konto_loeschen_anonym");
    }

    // Immer am gespeicherten Profil ausrichten, nicht nur wenn leer: Ein alter Tippwert würde sonst mitregistriert.
    private void NamenSetzen()
    {
        VornameFeld.Text = Auth.Vorname;
        NameFeld.Text = Auth.Name;
    }

    private bool FehlerZeigen(string? fehler)
    {
        FehlerLabel.Text = fehler ?? "";
        FehlerLabel.IsVisible = fehler != null;
        return fehler != null;
    }

    private async void OnLogin(object? sender, EventArgs e)
    {
        FehlerZeigen(null);
        if (FehlerZeigen(await Auth.LoginAsync(EmailFeld.Text ?? "", PasswortFeld.Text ?? ""))) return;
        PasswortFeld.Text = "";
        Anzeigen();
        NamenSetzen();
    }

    private async void OnRegister(object? sender, EventArgs e)
    {
        FehlerZeigen(null);
        if (FehlerZeigen(await Auth.RegistrierenAsync(EmailFeld.Text ?? "", PasswortFeld.Text ?? "",
                VornameFeld.Text ?? "", NameFeld.Text ?? ""))) return;
        PasswortFeld.Text = "";
        Anzeigen();
        // Soft-Modell: Konto ist sofort nutzbar (Demo-Rechte). Nur Hinweis, die E-Mail zu bestätigen.
        if (!Auth.EmailBestaetigt && await AktuelleSeite.WartenAsync() is { } seite)
            await seite.DisplayAlertAsync(L.T("konto_bestaetigung_titel"), L.T("konto_bestaetigung_text"), L.T("ok"));
    }

    private async void OnAbmelden(object? sender, EventArgs e)
    {
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        string frage = L.T("abmelden_frage") + (GruppeLive.Aktiv ? " " + L.T("konto_loeschen_gruppe") : "");
        if (!await seite.DisplayAlertAsync(L.T("logout_titel"), frage, L.T("logout_titel"), L.T("abbrechen"))) return;
        await Auth.AbmeldenAsync();
        EmailFeld.Text = "";
        Anzeigen();
        NamenSetzen();
    }

    // Konto löschen: Der Knopf klappt darunter Erklärung, Passwortfeld und die endgültigen Knöpfe auf.
    private void OnLoeschenAuf(object? sender, EventArgs e)
    {
        bool angemeldet = !Auth.Anonym;
        LoeschText.Text = L.T(angemeldet ? "konto_loeschen_frage" : "konto_loeschen_frage_anonym")
            + (GruppeLive.Aktiv ? " " + L.T("konto_loeschen_gruppe") : "")
            + (angemeldet ? "\n\n" + L.T("konto_loeschen_passwort") : "");
        LoeschPasswort.Text = "";
        LoeschPasswort.IsVisible = angemeldet;
        LoeschFehler.IsVisible = false;
        LoeschenBtn.IsVisible = false;
        LoeschCard.IsVisible = true;
    }

    private void OnLoeschenZu(object? sender, EventArgs e)
    {
        LoeschPasswort.Text = "";
        LoeschCard.IsVisible = false;
        LoeschenBtn.IsVisible = true;
    }

    private async void OnLoeschenJa(object? sender, EventArgs e)
    {
        if (!LoeschJaBtn.IsEnabled) return;
        LoeschJaBtn.IsEnabled = false;   // ein zweites Tippen träfe schon das neue Konto ohne Anmeldung
        try
        {
            var fehler = await Auth.KontoLoeschenAsync(LoeschPasswort.Text ?? "");
            LoeschFehler.Text = fehler ?? "";
            LoeschFehler.IsVisible = fehler != null;
            if (fehler != null) return;
            OnLoeschenZu(null, EventArgs.Empty);
            EmailFeld.Text = PasswortFeld.Text = "";
            Anzeigen();
            NamenSetzen();
            if (await AktuelleSeite.WartenAsync() is { } seite)
                await seite.DisplayAlertAsync(L.T("konto_loeschen"), L.T("konto_loeschen_ok"), L.T("ok"));
        }
        finally { LoeschJaBtn.IsEnabled = true; }
    }
}
