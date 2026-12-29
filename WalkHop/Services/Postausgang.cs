using System.Diagnostics;
using System.Text;

namespace WalkHop;

/// <summary>Was beim Senden eines Berichts herauskam.</summary>
public enum Zustellung
{
    /// <summary>Der Server hat den Bericht gespeichert.</summary>
    Angekommen,
    /// <summary>Keine Verbindung oder Server überlastet: später noch einmal versuchen.</summary>
    KeinNetz,
    /// <summary>Der Server will diesen einen Bericht nicht. Er bleibt liegen, hält die anderen aber nicht auf.</summary>
    Abgelehnt,
}

/// <summary>Zwischenspeicher für Absturzberichte und Protokolle auf dem Handy, eine Datei je Bericht. Gelöscht
/// wird eine Datei erst, wenn der Server sie bestätigt hat (Edgar, 29.12.2026: Abstürze auf dem Handy
/// aufheben, falls sie nicht verschickt werden können).
///
/// Vorher wurde das Protokoll VOR dem Senden gelöscht und nur bei einer Fehlermeldung zurückgeschrieben:
/// Beendete iOS die App während des Sendens, war es verloren.
///
/// Bewusst MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public sealed class Postausgang
{
    // Offene() sortiert nach Dateiname, damit gehen Abstürze (klein, wichtig) vor den Protokollen raus.
    public const string ArtAbsturz = "absturz";
    public const string ArtProtokoll = "protokoll";

    /// <summary>So viele Berichte je Art bleiben höchstens liegen, danach fällt der älteste weg.</summary>
    public const int MaxJeArt = 20;
    private const int MaxZeichen = 1_000_000;

    private readonly string _ordner;
    private readonly object _sperre = new();
    private readonly SemaphoreSlim _einerSendet = new(1, 1);

    public Postausgang(string ordner) => _ordner = ordner;

    /// <summary>Legt einen Bericht ab. Synchron und nie werfend: Der Absturz-Handler ruft das auf, während die
    /// App stirbt. Erst unter fremdem Namen schreiben, dann umbenennen, damit nie ein halber Bericht rausgeht.</summary>
    public bool Ablegen(string art, string text)
    {
        try
        {
            lock (_sperre)
            {
                Directory.CreateDirectory(_ordner);
                string ziel = NeuerPfad(art), roh = ziel + ".teil";
                File.WriteAllText(roh, text.Length > MaxZeichen ? text[..MaxZeichen] : text, Encoding.UTF8);
                File.Move(roh, ziel);
                Begrenzen(art);
            }
            return true;
        }
        catch (Exception e) { Debug.WriteLine(e); return false; }
    }

    /// <summary>Verschiebt eine fertige Datei in den Postausgang. Schlägt es fehl, bleibt sie, wo sie war.</summary>
    public bool Uebernehmen(string art, string quelle)
    {
        try
        {
            lock (_sperre)
            {
                if (!File.Exists(quelle)) return false;
                Directory.CreateDirectory(_ordner);
                File.Move(quelle, NeuerPfad(art));
                Begrenzen(art);
            }
            return true;
        }
        catch (Exception e) { Debug.WriteLine(e); return false; }
    }

    /// <summary>Alle wartenden Berichte, Abstürze zuerst, je Art der älteste zuerst.</summary>
    public IReadOnlyList<string> Offene()
    {
        try
        {
            if (!Directory.Exists(_ordner)) return [];
            return Directory.GetFiles(_ordner, "*.txt").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToList();
        }
        catch (Exception e) { Debug.WriteLine(e); return []; }
    }

    public int Abstuerze => Offene().Count(p => ArtVon(p) == ArtAbsturz);

    public long Bytes()
    {
        try { return Offene().Sum(p => new FileInfo(p).Length); }
        catch (Exception e) { Debug.WriteLine(e); return 0; }   // Datei ging gerade raus
    }

    public void LoescheAlles()
    {
        foreach (string pfad in Offene()) Loeschen(pfad);
    }

    /// <summary>Schickt alles, was wartet, nacheinander weg. Ohne Netz hört der Durchgang beim ersten Bericht
    /// auf. Zwei Aufrufe zugleich senden nichts doppelt, der zweite wartet auf den ersten.</summary>
    /// <param name="senden">Bekommt Art und Text und sagt, was daraus wurde.</param>
    public async Task<Zustellung> LeerenAsync(Func<string, string, Task<Zustellung>> senden)
    {
        await _einerSendet.WaitAsync().ConfigureAwait(false);
        try
        {
            var gesamt = Zustellung.Angekommen;
            foreach (string pfad in Offene())
            {
                string text;
                try { text = await File.ReadAllTextAsync(pfad, Encoding.UTF8).ConfigureAwait(false); }
                catch (IOException e) { Debug.WriteLine(e); continue; }   // inzwischen gelöscht oder verdrängt
                if (string.IsNullOrWhiteSpace(text)) { Loeschen(pfad); continue; }

                switch (await senden(ArtVon(pfad), text).ConfigureAwait(false))
                {
                    case Zustellung.Angekommen: Loeschen(pfad); break;
                    case Zustellung.KeinNetz: return Zustellung.KeinNetz;
                    default: gesamt = Zustellung.Abgelehnt; break;
                }
            }
            return gesamt;
        }
        finally { _einerSendet.Release(); }
    }

    // Die Zeit steht vorne, damit der Name nach Alter sortiert. Der Zusatz trennt Berichte derselben Millisekunde.
    private string NeuerPfad(string art) =>
        Path.Combine(_ordner, $"{art}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.txt");

    private static string ArtVon(string pfad) => Path.GetFileName(pfad).Split('_')[0];

    private void Begrenzen(string art)
    {
        var dieserArt = Offene().Where(p => ArtVon(p) == art).ToList();
        foreach (string pfad in dieserArt.Take(dieserArt.Count - MaxJeArt)) Loeschen(pfad);
    }

    private static void Loeschen(string pfad)
    {
        try { File.Delete(pfad); }
        catch (Exception e) { Debug.WriteLine(e); }
    }
}
