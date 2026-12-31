using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WalkHop;

/// <summary>Fängt Fehler auf, die kein catch behandelt: Dann scheitert nur die eine Aktion, und die App läuft weiter
/// (Edgar, 31.12.2026). Verschwiegen wird keiner: Jede Stelle meldet sich einmal je Start wie jeder andere Fehler, mit
/// Fenster und Protokoll an den Server.
///
/// Wer hier abliefert, steht in <c>NetzSpanner</c>. Nicht auffangen lassen sich Hänger (iOS beendet eine App, die 10 bis 20 s
/// nicht antwortet), Speichermangel und Abstürze in fremdem Maschinencode.
///
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public static partial class Sicherheitsnetz
{
    private static readonly ConcurrentDictionary<string, int> _gefangen = new();
    private static volatile bool _scharf;

    /// <summary>Ab jetzt auffangen. Erst aufrufen, wenn das Fenster steht: Scheitert schon der Start, bliebe sonst eine leere
    /// Seite stehen, und die ist schlimmer als ein Absturz mit Bericht und Neustart.</summary>
    public static void Scharfstellen() => _scharf = true;

    /// <summary>Führt die Arbeit aus; ein Fehler darin kommt nicht beim Aufrufer an.</summary>
    public static void Geschuetzt(Action arbeit)
    {
        try { arbeit(); }
        catch (Exception ex) when (Fangen(ex)) { }
    }

    /// <summary>Meldet den Fehler und sagt, ob er damit erledigt ist. Gedacht für <c>catch … when (Fangen(ex))</c>: Bei false
    /// läuft er mit vollständiger Aufrufliste weiter wie bisher. Wirft nie.</summary>
    public static bool Fangen(Exception ex)
    {
        if (!_scharf || ex is OutOfMemoryException) return false;
        try { Melden(ex); }
        catch (Exception e) { Debug.WriteLine(e); }
        return true;
    }

    private static void Melden(Exception ex)
    {
        string stelle = Stelle(ex);
        if (Meldung.IstFunkloch(ex))
        {
            Meldung.Notiz("NETZ", $"{stelle}: keine Verbindung ({ex.GetType().Name})");
            return;
        }
        int mal = _gefangen.AddOrUpdate($"{stelle}|{ex.GetType().Name}", 1, (_, n) => n + 1);
        if (mal == 1) Meldung.Fehler($"Unerwarteter Fehler ({stelle})", ex);
        // Beim 2., 4., 8. … Mal: Ein Zeitgeber, der jede Sekunde scheitert, füllte sonst das Protokoll.
        else if ((mal & (mal - 1)) == 0) Meldung.Notiz("AUFGEFANGEN", $"{stelle}: {ex.GetType().Name} zum {mal}. Mal");
    }

    /// <summary>Oberste eigene Methode in der Aufrufliste, etwa „UebersichtPage.FotoBetrachten". Aus dem Text gelesen, weil die
    /// Methoden selbst in der verkleinerten iPhone-Fassung nicht abfragbar sind.</summary>
    internal static string Stelle(Exception ex)
    {
        foreach (Match m in EigeneMethode().Matches(ex.StackTrace ?? ""))
        {
            string klasse = m.Groups[1].Value, rest = m.Groups[2].Value;
            if (klasse is nameof(Sicherheitsnetz) or nameof(GeschuetzterKontext)) continue;
            // async-Methoden und Lambdas stehen dort als „<Name>d__12.MoveNext" und „<>c.<Name>b__3".
            var umgebaut = NameInKlammern().Match(rest);
            string methode = umgebaut.Success ? umgebaut.Groups[1].Value : rest[(rest.LastIndexOf('.') + 1)..];
            return $"{klasse}.{methode.Trim()}";
        }
        return "unbekannte Stelle";
    }

    [GeneratedRegex(@"\bWalkHop\.(\w+)([^(\r\n]*)\(")]
    private static partial Regex EigeneMethode();

    [GeneratedRegex(@"<(\w+)>")]
    private static partial Regex NameInKlammern();
}
