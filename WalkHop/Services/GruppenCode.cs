using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace WalkHop;

/// <summary>Gruppen-Codes: „Arrecife-4k7mq2xp" = größter Ort in der Nähe + Zufallsteil. Verglichen wird immer die
/// gesäuberte Fassung („arrecife4k7mq2xp"); darum verstehen auch ältere Apps und die Webseite die neuen Codes.</summary>
public static class GruppenCode
{
    public const int MaxLaenge = 32;      // wie der Server
    // Der Code ist der einzige Schlüssel zu den Live-Positionen und der Ort ist leicht zu erraten:
    // Der Zufallsteil bleibt so lang wie früher der ganze Code.
    public const int ZufallLaenge = 8;
    // Verwechslungsarme Basis (ohne 0/o/1/l).
    private const string Abc = "abcdefghijkmnpqrstuvwxyz23456789";

    /// <summary>Neuer Code; ohne Ort nur der Zufallsteil.</summary>
    public static string Neu(string? ort)
    {
        var zufall = new StringBuilder(ZufallLaenge);
        foreach (var b in RandomNumberGenerator.GetBytes(ZufallLaenge)) zufall.Append(Abc[b % Abc.Length]);
        var vorsatz = OrtTeil(ort);
        return vorsatz.Length == 0 ? zufall.ToString() : vorsatz + "-" + zufall;
    }

    /// <summary>Wie der Server säubern: nur ASCII-Buchstaben und -Ziffern, klein, höchstens 32 Zeichen.</summary>
    public static string Saeubern(string? roh)
    {
        var sb = new StringBuilder(MaxLaenge);
        foreach (var c in roh ?? "")
        {
            if (!char.IsAsciiLetterOrDigit(c)) continue;
            sb.Append(char.ToLowerInvariant(c));
            if (sb.Length >= MaxLaenge) break;
        }
        return sb.ToString();
    }

    /// <summary>Lesbare Fassung für Anzeige und Link: Groß-/Kleinschreibung bleibt, Trennzeichen werden Bindestriche.</summary>
    public static string Lesbar(string? roh)
    {
        var sb = new StringBuilder();
        int zeichen = 0;
        foreach (var c in roh ?? "")
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(c);
                if (++zeichen >= MaxLaenge) break;
            }
            else if (c is '-' or ' ' && sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return sb.ToString().TrimEnd('-');
    }

    // „San Bartolomé" → „San-Bartolome", „Köln" → „Koeln": Der Code steht in einem Link. Zu lange Namen werden an
    // einer Wortgrenze gekürzt, damit der Zufallsteil nie abgeschnitten wird.
    private static string OrtTeil(string? ort)
    {
        var ascii = new StringBuilder();
        foreach (var c in (ort ?? "").Normalize(NormalizationForm.FormC))
            ascii.Append(c switch
            {
                'ä' => "ae", 'ö' => "oe", 'ü' => "ue", 'Ä' => "Ae", 'Ö' => "Oe", 'Ü' => "Ue", 'ß' => "ss",
                _ => OhneAkzent(c),
            });
        var woerter = ascii.ToString().Split(new[] { ' ', '-', '/', '(', ')', ',', '.', '\'', '’' }, StringSplitOptions.RemoveEmptyEntries);
        var teil = "";
        int zeichen = 0;
        foreach (var roh in woerter)
        {
            var wort = Lesbar(roh);
            if (wort.Length == 0) continue;
            int platz = MaxLaenge - ZufallLaenge - zeichen;
            if (wort.Length > platz)
            {
                if (teil.Length == 0) teil = wort[..platz];
                break;
            }
            teil += (teil.Length == 0 ? "" : "-") + wort;
            zeichen += wort.Length;
        }
        return teil;
    }

    private static string OhneAkzent(char c)
        => string.Concat(c.ToString().Normalize(NormalizationForm.FormD)
            .Where(z => CharUnicodeInfo.GetUnicodeCategory(z) != UnicodeCategory.NonSpacingMark));
}
