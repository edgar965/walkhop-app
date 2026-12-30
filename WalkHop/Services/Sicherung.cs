using System.Net.Http;

namespace WalkHop;

/// <summary>Letzte gute Antwort des Servers als Datei: springt ein, wenn er nicht erreichbar ist. „Offline
/// speichern“ legt nur Kacheln und Fotos ab; ohne diese Kopie fehlen nach einem Start ohne Netz die Tour selbst
/// und die Liste der geladenen Regionen (im Flugmodus gesehen, 30.12.2026).</summary>
public sealed class Sicherung(string pfad)
{
    // Mit Kopie lohnt langes Warten nicht: Im Funkloch meldet das Handy oft Netz, es kommt aber nichts an.
    private static readonly TimeSpan WartenMitKopie = TimeSpan.FromSeconds(10);

    /// <summary>Holt die Adresse vom Server, sonst die Kopie. Ohne Kopie bleibt die Ausnahme beim Aufrufer.</summary>
    public async Task<(string Text, bool AusKopie)> HolenAsync(HttpClient http, string url)
    {
        bool kopie = File.Exists(pfad);
        try
        {
            using var frist = new CancellationTokenSource(kopie ? WartenMitKopie : http.Timeout);
            return (await http.GetStringAsync(url, frist.Token), false);
        }
        catch (Exception ex) when (kopie)
        {
            Meldung.Notiz("NETZ", $"{Path.GetFileName(pfad)}: Server nicht erreichbar ({ex.GetType().Name}), nehme die Kopie");
            return (await File.ReadAllTextAsync(pfad), true);
        }
    }

    /// <summary>Merkt sich eine geprüfte Antwort. Erst daneben schreiben, dann tauschen: Ein Abbruch
    /// mittendrin lässt die alte Kopie heil.</summary>
    public void Merken(string text)
    {
        try
        {
            File.WriteAllText(pfad + ".neu", text);
            File.Move(pfad + ".neu", pfad, true);
        }
        catch (Exception ex) { Meldung.Notiz("NETZ", $"{Path.GetFileName(pfad)} nicht gespeichert: {ex.Message}"); }
    }
}
