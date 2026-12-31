using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Storage;

namespace WalkHop;

// Abmelden und Konto löschen. Beides endet gleich: Alles Kontogebundene verschwindet vom Handy, und die App
// bekommt ein neues Konto ohne Anmeldung.
public static partial class Auth
{
    public static async Task AbmeldenAsync()
    {
        GruppeLoesen();
        await RoutenAbgleich.VorAbmeldenAsync();
        if (Angemeldet)
        {
            try { using var _ = await PostAsync("/api/logout/", "{}"); }
            catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Abmelden", ex); }
        }
        await NeuBeginnenAsync();
    }

    /// <summary>Löscht das Konto auf dem Server samt allem, was dazugehört. Gibt null bei Erfolg, sonst die
    /// Fehlermeldung; dann bleibt alles, wie es war. Ein Konto ohne Anmeldung hat kein Passwort.</summary>
    public static async Task<string?> KontoLoeschenAsync(string passwort)
    {
        if (!Angemeldet) return L.T("konto_server_weg");
        try
        {
            using var antwort = await PostAsync("/api/konto/loeschen/", JsonSerializer.Serialize(new { passwort }));
            if (!antwort.IsSuccessStatusCode)
            {
                try
                {
                    using var d = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync());
                    if (TextFeld(d.RootElement, "error") is { Length: > 0 } text) return text;
                }
                catch (JsonException) { /* Fehlerseite statt JSON */ }
                return L.T("konto_loeschen_fehler", (int)antwort.StatusCode);
            }
        }
        catch (Exception ex) { Meldung.Nebenbei("Konto löschen", ex); return L.T("konto_server_weg"); }

        // Erst nach dem Erfolg: Bei falschem Passwort bliebe sonst die Gruppe verlassen.
        GruppeLoesen();
        _token = null;                            // der Server kennt es nicht mehr; die Routen hat er mitgelöscht
        await RoutenAbgleich.VorAbmeldenAsync();
        await NeuBeginnenAsync();
        return null;
    }

    private static async Task<HttpResponseMessage> PostAsync(string pfad, string json)
    {
        using var anfrage = new HttpRequestMessage(HttpMethod.Post, AppConfig.ApiBase + pfad)
        { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        anfrage.Headers.Add("Authorization", "Token " + _token);
        return await _http.SendAsync(anfrage);
    }

    // Das nächste Konto auf diesem Handy ist nicht in der Gruppe des vorigen und heißt dort nicht wie dieses
    // (Edgar, 31.12.2026). Ohne Netz bleibt die Abmeldung beim Server vorgemerkt (GruppenSpur).
    private static void GruppeLoesen()
    {
        if (GruppeLive.Aktiv) GruppeLive.Verlassen();
        Einst.GruppenName = "";
    }

    private static async Task NeuBeginnenAsync()
    {
        _token = null;
        // Ausnahme hier (z. B. Keystore/Plattform-Fehler) darf den Logout NICHT abbrechen.
        try { SecureStorage.Default.Remove("apptoken"); }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Token löschen", ex); }
        // ALLE konto-/profilgebundenen Werte löschen – inkl. lokal gemerktem Namen
        // (sonst sähe der nächste Nutzer auf einem geteilten Gerät den Namen des vorigen)
        // und Gratis-Kontingent (sonst bliebe ein erhöhtes Premium-Limit stehen).
        foreach (var k in new[] { "k_anonym", "k_email", "k_vorname", "k_name", "k_plan",
                                  "k_premium", "k_alle", "k_routen", "k_gratis", "k_cr", "k_off",
                                  "k_stufe", "k_ebest", "k_minlim", "k_minhs" })
            Preferences.Remove(k);
        _limitGemeldet = false;
        await GeraetKontoAsync();   // sofort neues anonymes Konto
    }
}
