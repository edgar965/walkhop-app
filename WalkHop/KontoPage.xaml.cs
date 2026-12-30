using Microsoft.Maui.ApplicationModel;

namespace WalkHop;

public partial class KontoPage : ContentPage
{
    public KontoPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        L.Geaendert += Anzeigen;   // bei Sprachwechsel die imperativ gesetzten Status-Texte neu rendern
        Anzeigen();   // sofort der gemerkte Stand: Bei schlechtem Netz stand hier solange „Testkonto“ mit Anmeldefeldern
        await Auth.AktualisiereAsync();
        Anzeigen();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        L.Geaendert -= Anzeigen;
    }

    private void Anzeigen()
    {
        bool angemeldet = !Auth.Anonym && !string.IsNullOrEmpty(Auth.Email);
        // Vollzugriff (Premium ODER Admin) → „Premium"; Admin/Alle-Funktionen → „alle Funktionen".
        StatusTitel.Text = Auth.Vollzugriff
            ? (Auth.IstAdmin ? L.T("konto_premium_alle") : L.T("konto_premium"))
            : (angemeldet ? L.T("konto_titel") : L.T("konto_testkonto"));
        StatusZeile.Text = angemeldet ? L.T("konto_status_angemeldet", Auth.Email)
            : L.T("konto_status_anonym");
        KontingentZeile.Text = Auth.Vollzugriff
            ? L.T("konto_kontingent_unbegrenzt")
            : L.T("konto_kontingent_genutzt", Auth.RoutenHeute, Auth.GratisProTag, Auth.CreditsRouten, Auth.OfflineGekauft);

        // Das Limit setzt der Server; ein fester Text widersprach der Zeile darüber („0/1“ gegen „2“).
        // Bei Vollzugriff meldet er das Limit der eigenen Stufe, nicht das der Gratis-Stufe.
        int gratis = Auth.Vollzugriff ? 0 : Auth.GratisProTag;
        TarifGratis.Text = gratis switch
        {
            1 => L.T("konto_tarif_gratis_1"),
            > 1 => L.T("konto_tarif_gratis", gratis),
            _ => L.T("konto_tarif_gratis_offen"),
        };
        AuthCard.IsVisible = !angemeldet;
        AbmeldenBtn.IsVisible = angemeldet;
        KaufenBtn.IsVisible = !Auth.Vollzugriff;   // „Premium freischalten" NUR ohne Vollzugriff
        AuthTitel.Text = Auth.Anonym ? L.T("auth_titel_anlegen") : L.T("auth_titel_anmelden");
    }

    private async void OnLogin(object? sender, EventArgs e)
    {
        FehlerLabel.IsVisible = false;
        var fehler = await Auth.LoginAsync(EmailFeld.Text ?? "", PasswortFeld.Text ?? "");
        if (fehler != null) { FehlerLabel.Text = fehler; FehlerLabel.IsVisible = true; return; }
        PasswortFeld.Text = "";
        Anzeigen();
    }

    private async void OnRegister(object? sender, EventArgs e)
    {
        FehlerLabel.IsVisible = false;
        // Diese Seite hat keine Namensfelder – schon gepflegte Namen (z. B. aus den
        // Einstellungen) mitgeben, sonst würden sie bei der Registrierung geleert.
        var fehler = await Auth.RegistrierenAsync(EmailFeld.Text ?? "", PasswortFeld.Text ?? "",
            Auth.Vorname, Auth.Name);
        if (fehler != null) { FehlerLabel.Text = fehler; FehlerLabel.IsVisible = true; return; }
        PasswortFeld.Text = "";
        Anzeigen();
        // Soft-Modell: Konto ist sofort nutzbar (Demo-Rechte). Nur Hinweis, die E-Mail zu bestätigen.
        if (!Auth.EmailBestaetigt)
            await DisplayAlertAsync(L.T("konto_bestaetigung_titel"), L.T("konto_bestaetigung_text"), L.T("ok"));
    }

    private async void OnAbmelden(object? sender, EventArgs e)
    {
        bool ja = await DisplayAlertAsync(L.T("logout_titel"), L.T("abmelden_frage"), L.T("logout_titel"), L.T("abbrechen"));
        if (!ja) return;
        await Auth.AbmeldenAsync();
        Anzeigen();
    }

    private async void OnKaufen(object? sender, EventArgs e)
    {
        // Stufe 2: In-App-Kauf (StoreKit/Play Billing). Vorerst Hinweis + Web-Kauf.
        bool web = await DisplayAlertAsync(L.T("premium_titel"), L.T("premium_text"),
            L.T("premium_website"), L.T("schliessen"));
        if (web) { try { await Launcher.OpenAsync("https://spin1more.com/konto/"); } catch (Exception ex) { Meldung.Fehler("Website öffnen", ex); } }
    }
}
