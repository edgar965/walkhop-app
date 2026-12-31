using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace WalkHop;

/// <summary>Holt eine große Datei. Bricht die Verbindung ab, geht es an derselben Stelle weiter, auch nach einem
/// Neustart der App: Das Angefangene liegt als „.teil“ neben dem Ziel.</summary>
public sealed class DateiLader(HttpClient http, TimeSpan stille, TimeSpan pause)
{
    public const string TeilEndung = ".teil";
    private const int Versuche = 4;   // so oft hintereinander, ohne dass ein Byte ankam

    /// <summary>Wirft, wenn nichts mehr ankommt oder die Prüfsumme nicht stimmt; <paramref name="ziel"/> gibt es nur
    /// vollständig und geprüft.</summary>
    /// <param name="fortschritt">Bytes, die schon auf dem Gerät liegen.</param>
    public async Task HolenAsync(string url, string ziel, long groesse, string sha256, Action<long>? fortschritt = null)
    {
        string teil = ziel + TeilEndung;
        for (int fehler = 0; ;)
        {
            long vorher = Laenge(teil);
            try { await WeiterAsync(url, teil, groesse, fortschritt); break; }
            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or TimeoutException)
            {
                fehler = Laenge(teil) > vorher ? 1 : fehler + 1;
                Meldung.Notiz("KARTENDATEI", $"{Path.GetFileName(ziel)} bei {Laenge(teil)} von {groesse}: {ex.Message}");
                if (fehler >= Versuche) throw;
                await Task.Delay(pause * fehler);
            }
        }
        bool stimmt;
        await using (var ein = File.OpenRead(teil))
            stimmt = Convert.ToHexString(await SHA256.HashDataAsync(ein)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
        if (!stimmt)
        {
            File.Delete(teil);   // sonst käme bei jedem neuen Versuch derselbe Fehler
            throw new InvalidDataException("Prüfsumme stimmt nicht: " + url);
        }
        File.Move(teil, ziel, overwrite: true);
    }

    private async Task WeiterAsync(string url, string teil, long groesse, Action<long>? fortschritt)
    {
        long da = Laenge(teil);
        if (da == groesse) return;
        if (da > groesse) { File.Delete(teil); da = 0; }

        using var anfrage = new HttpRequestMessage(HttpMethod.Get, url);
        if (da > 0) anfrage.Headers.Range = new RangeHeaderValue(da, null);
        using var antwort = await http.SendAsync(anfrage, HttpCompletionOption.ResponseHeadersRead);
        antwort.EnsureSuccessStatusCode();
        bool weiter = antwort.StatusCode == HttpStatusCode.PartialContent;   // sonst kommt die Datei von vorn
        if (!weiter) da = 0;

        await using var ein = await antwort.Content.ReadAsStreamAsync();
        await using var aus = new FileStream(teil, weiter ? FileMode.Append : FileMode.Create);
        var puffer = new byte[128 * 1024];
        // WaitAsync statt Abbruchmarke: Das Lesen aus dem Java-Datenstrom unter Android lässt sich nicht abbrechen.
        while (await ein.ReadAsync(puffer).AsTask().WaitAsync(stille) is > 0 and var n)
        {
            await aus.WriteAsync(puffer.AsMemory(0, n));
            da += n;
            fortschritt?.Invoke(da);
        }
        if (da < groesse) throw new IOException("Verbindung vorzeitig beendet");
    }

    private static long Laenge(string datei) => File.Exists(datei) ? new FileInfo(datei).Length : 0;
}
