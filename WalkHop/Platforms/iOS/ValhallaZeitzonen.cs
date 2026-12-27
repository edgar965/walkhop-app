using System.Formats.Tar;
using Foundation;

namespace WalkHop;

/// <summary>Valhalla liest auf iOS seine Zeitzonen aus Library/tzdata (HowardHinnant/date). Die Dateien
/// liefert valhalla-mobile sonst über sein Swift-Paket (ValhallaFileManager.injectTzdataIntoLibrary);
/// wir binden nur die Bibliothek ein und entpacken sie darum selbst.</summary>
public static class ValhallaZeitzonen
{
    // Mit der Fassung in tools/valhalla_ios.sh erhöhen, dann wird neu entpackt.
    private const string Fassung = "valhalla-mobile-0.6.6";

    public static void Bereitstellen()
    {
        var ziel = Path.Combine(
            NSSearchPath.GetDirectories(NSSearchPathDirectory.LibraryDirectory, NSSearchPathDomain.User)[0], "tzdata");
        var marke = Path.Combine(ziel, Fassung);
        if (File.Exists(marke)) return;

        using var quelle = typeof(ValhallaZeitzonen).Assembly.GetManifestResourceStream("tzdata.tar")
            ?? throw new InvalidOperationException("tzdata.tar fehlt in der App");
        if (Directory.Exists(ziel)) Directory.Delete(ziel, true);
        Directory.CreateDirectory(ziel);
        using var tar = new TarReader(quelle);
        while (tar.GetNextEntry() is { } eintrag)
        {
            // Nur echte Dateien der obersten Ebene; „._…" sind macOS-Beigaben.
            var name = Path.GetFileName(eintrag.Name);
            if (eintrag.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile)
                || name.Length == 0 || name.StartsWith("._")) continue;
            eintrag.ExtractToFile(Path.Combine(ziel, name), true);
        }
        File.WriteAllText(marke, "");   // erst jetzt gilt der Ordner als vollständig
    }
}
