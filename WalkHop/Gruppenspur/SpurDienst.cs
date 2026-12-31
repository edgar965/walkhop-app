using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace WalkHop;

/// <summary>Was bei einem Aufruf der Gruppenspur herauskam.</summary>
public enum SpurErgebnis
{
    Ok,
    /// <summary>Kein Netz, Server überlastet oder ohne Gruppenspur: später noch einmal versuchen.</summary>
    Spaeter,
    /// <summary>Der Server kennt den Schlüssel nicht mehr: aus der Gruppe entfernt.</summary>
    KeinMitglied,
    /// <summary>Die Gruppe hat schon so viele Mitglieder, wie ihr Ersteller zulässt.</summary>
    Voll,
}

/// <summary>Aufrufe der Gruppenspur (Server: core/gruppenspur_views.py). Der Schlüssel aus dem Beitritt steht in der
/// Kopfzeile, nie in der Adresse. Nie werfend; Fehler stehen im Protokoll.</summary>
public sealed class SpurDienst
{
    private readonly HttpClient _http;
    private readonly string _basis;

    public SpurDienst(string basis, HttpMessageHandler? handler = null)
    {
        _basis = basis;
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(15);
    }

    /// <summary>Tritt bei. <paramref name="groesse"/> gilt nur, wenn die Gruppe dadurch entsteht.</summary>
    public async Task<(SpurErgebnis Ergebnis, string Schluessel)> BeitretenAsync(string code, string name, int groesse)
    {
        var (ergebnis, text) = await RufeAsync(HttpMethod.Post, code, "beitreten.json", "", new { name, groesse });
        if (ergebnis != SpurErgebnis.Ok) return (ergebnis, "");
        try
        {
            using var doc = JsonDocument.Parse(text);
            return (SpurErgebnis.Ok, doc.RootElement.GetProperty("schluessel").GetString() ?? "");
        }
        catch (Exception ex) { Unlesbar("Beitritt", ex); return (SpurErgebnis.Spaeter, ""); }
    }

    /// <summary>Liest die Wege aller Mitglieder. Stand null bei <see cref="SpurErgebnis.Ok"/> heißt: nichts Neues seit
    /// <paramref name="fassung"/>.</summary>
    public async Task<(SpurErgebnis Ergebnis, SpurStand? Stand)> LesenAsync(string code, string schluessel, long fassung)
    {
        var (ergebnis, text) = await RufeAsync(HttpMethod.Get, code, "spur.json?fassung=" + fassung.ToString(CultureInfo.InvariantCulture), schluessel);
        if (ergebnis != SpurErgebnis.Ok) return (ergebnis, null);
        try { return (SpurErgebnis.Ok, SpurStand.Lesen(text)); }
        catch (Exception ex) { Unlesbar("Wege", ex); return (SpurErgebnis.Spaeter, null); }
    }

    public async Task<SpurErgebnis> SendenAsync(string code, string schluessel, SpurPunkt[] punkte, SpurPunkt? ort)
        => (await RufeAsync(HttpMethod.Post, code, "spur.json", schluessel,
            new { punkte = punkte.Select(Feld).ToArray(), ort = ort is { } o ? Feld(o) : null })).Ergebnis;

    public async Task<SpurErgebnis> WegLoeschenAsync(string code, string schluessel)
        => (await RufeAsync(HttpMethod.Delete, code, "spur.json", schluessel)).Ergebnis;

    public async Task<SpurErgebnis> UmbenennenAsync(string code, string schluessel, string name)
        => (await RufeAsync(HttpMethod.Post, code, "mitglied.json", schluessel, new { name })).Ergebnis;

    public async Task<SpurErgebnis> GroesseSetzenAsync(string code, string schluessel, int groesse)
        => (await RufeAsync(HttpMethod.Post, code, "groesse.json", schluessel, new { groesse })).Ergebnis;

    public async Task<SpurErgebnis> VerlassenAsync(string code, string schluessel)
        => (await RufeAsync(HttpMethod.Delete, code, "mitglied.json", schluessel)).Ergebnis;

    public async Task<SpurErgebnis> EntfernenAsync(string code, string schluessel, long id)
        => (await RufeAsync(HttpMethod.Delete, code, "mitglied.json?id=" + id.ToString(CultureInfo.InvariantCulture), schluessel)).Ergebnis;

    private static double[] Feld(SpurPunkt p)
        => p.NachFahrt ? new[] { p.Zeit, p.Lat, p.Lon, 1 } : new[] { p.Zeit, p.Lat, p.Lon };

    private async Task<(SpurErgebnis Ergebnis, string Text)> RufeAsync(HttpMethod art, string code, string pfad, string schluessel, object? daten = null)
    {
        try
        {
            using var anfrage = new HttpRequestMessage(art, $"{_basis}/navi/gruppe/{code}/{pfad}");
            if (schluessel.Length > 0) anfrage.Headers.Add("X-Gruppen-Schluessel", schluessel);
            if (daten != null) anfrage.Content = new StringContent(JsonSerializer.Serialize(daten), Encoding.UTF8, "application/json");
            using var antwort = await _http.SendAsync(anfrage).ConfigureAwait(false);
            var text = await antwort.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (antwort.IsSuccessStatusCode) return (SpurErgebnis.Ok, text);
            Meldung.Notiz("GRUPPE", $"{art} {pfad.Split('?')[0]}: HTTP {(int)antwort.StatusCode}");
            // Nur die eigene Antwort des Servers wirft jemanden aus der Gruppe, keine Sperrseite eines Netzes dazwischen.
            bool vomServer = antwort.Content.Headers.ContentType?.MediaType == "application/json";
            return (antwort.StatusCode switch
            {
                HttpStatusCode.Forbidden when vomServer => SpurErgebnis.KeinMitglied,
                HttpStatusCode.Conflict when vomServer => SpurErgebnis.Voll,
                _ => SpurErgebnis.Spaeter,
            }, "");
        }
        catch (Exception ex)
        {
            Meldung.Notiz("GRUPPE", $"{art} {pfad.Split('?')[0]}: {ex.GetType().Name}");
            return (SpurErgebnis.Spaeter, "");
        }
    }

    private static void Unlesbar(string was, Exception ex) => Meldung.Notiz("GRUPPE", $"{was} nicht lesbar: {ex.GetType().Name} {ex.Message}");
}
