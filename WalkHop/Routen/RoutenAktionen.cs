using System.Globalization;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Storage;

namespace WalkHop;

/// <summary>Was man mit einer Route aus der Liste tun kann: auf der Karte zeigen, umbenennen, als GPX teilen, löschen.</summary>
internal static class RoutenAktionen
{
    private const int NameMax = 60;   // der Server nimmt bis zu 200 Zeichen

    internal static string Datum(DateOnly tag) => tag.ToString(L.T("routen_tag_format"), CultureInfo.CurrentCulture);

    /// <summary>„Mi, 30.12. · Arrecife"; ein eigener Name ersetzt den Ort.</summary>
    internal static string Titel(RoutenZeile z)
    {
        string dazu = z.Name.Length > 0 ? z.Name : z.Ort;
        return dazu.Length > 0 ? Datum(z.Tag) + " · " + dazu : Datum(z.Tag);
    }

    internal static async Task ZeigenAsync(Page seite, RoutenZeile z)
    {
        if (await TeileAsync(seite, z) is not { } teile) return;
        UebersichtPage.GeplanteRoute = new GezeigteRoute(
            z.Name.Length > 0 ? z.Name : L.T("routen_vom", Datum(z.Tag)), teile);
        await Shell.Current.GoToAsync("//start");
    }

    /// <summary>Fragt, was geschehen soll, und tut es. True, wenn sich die Liste geändert hat.</summary>
    internal static async Task<bool> MenueAsync(Page seite, RoutenZeile z)
    {
        string umbenennen = L.T("routen_umbenennen"), teilen = L.T("routen_gpx"), loeschen = L.T("routen_loeschen");
        string[] wahl = z.NurImKonto ? [teilen] : [umbenennen, teilen];
        string antwort = await seite.DisplayActionSheetAsync(Titel(z), L.T("abbrechen"), loeschen, wahl);
        if (antwort == umbenennen) return await UmbenennenAsync(seite, z);
        if (antwort == loeschen) return await LoeschenAsync(seite, z);
        if (antwort == teilen) await TeilenAsync(seite, z);
        return false;
    }

    private static async Task<bool> UmbenennenAsync(Page seite, RoutenZeile z)
    {
        string name = await seite.DisplayPromptAsync(L.T("routen_name_titel"), L.T("routen_name_msg"),
            L.T("ok"), L.T("abbrechen"), null, maxLength: NameMax, initialValue: z.Name);
        if (name == null) return false;
        name = name.Trim();
        Tagesweg.Ordner.Aendern(z.Tag, e => e with { Name = name.Length > 0 ? name : null });
        RoutenAbgleich.Anstossen();
        return true;
    }

    private static async Task TeilenAsync(Page seite, RoutenZeile z)
    {
        if (await TeileAsync(seite, z) is not { } teile) return;
        // Nur die zuletzt geteilte Datei bleibt liegen; den Cache räumt das Handy selbst auf.
        string ordner = Path.Combine(FileSystem.CacheDirectory, "gpx");
        if (Directory.Exists(ordner)) Directory.Delete(ordner, true);
        Directory.CreateDirectory(ordner);
        string datei = Path.Combine(ordner, $"WalkHop_{RoutenOrdner.TagText(z.Tag)}.gpx");
        await File.WriteAllTextAsync(datei, GpxText.Schreiben(Titel(z), teile));
        await Share.Default.RequestAsync(new ShareFileRequest(Titel(z), new ShareFile(datei, "application/gpx+xml")));
    }

    private static async Task<bool> LoeschenAsync(Page seite, RoutenZeile z)
    {
        string frage = L.T(z.NurImKonto ? "routen_loeschen_konto" : z.ImKonto ? "routen_loeschen_beide" : "routen_loeschen_hier");
        if (!await seite.DisplayAlertAsync(Titel(z), frage, L.T("routen_loeschen"), L.T("abbrechen"))) return false;
        if (!z.NurImKonto) Tagesweg.Loeschen(z.Tag);
        // Hat dieses Gerät die Route selbst hochgeladen, ist sie jetzt vorgemerkt und der Abgleich löscht sie dort.
        if (z.Lokal?.AufServer == true) RoutenAbgleich.Anstossen();
        else if (z.Server != null && !await RoutenAbgleich.Dienst.LoeschenAsync(z.Server))
            await seite.DisplayAlertAsync(L.T("fehler_titel"), L.T("routen_server_fehler"), L.T("ok"));
        return true;
    }

    // Die Linien der Route, oder null nach einem Hinweis, warum es nicht ging.
    private static async Task<List<List<SpurPunkt>>?> TeileAsync(Page seite, RoutenZeile z)
    {
        var punkte = z.Lokal != null ? await Task.Run(() => Tagesweg.Ordner.Lesen(z.Tag)) : await RoutenAbgleich.Dienst.PunkteAsync(z.Server!);
        var teile = Wegteile.Teilen(punkte ?? []).Where(t => t.Count > 1).ToList();
        if (teile.Count > 0) return teile;
        await seite.DisplayAlertAsync(L.T("fehler_titel"), L.T(punkte == null ? "routen_server_fehler" : "routen_ohne_weg"), L.T("ok"));
        return null;
    }
}
