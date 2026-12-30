namespace WalkHop;

/// <summary>Fragt vor jedem Beitritt, ob die Gruppe den eigenen Standort und Weg sehen darf. Mit dem Beitritt stimmt man
/// dem Speichern zu (Edgar, 30.12.2026); darum muss vorher dastehen, was gespeichert wird und wer es sieht.</summary>
internal static class GruppenZustimmung
{
    /// <summary>True, wenn der Nutzer zustimmt.</summary>
    public static Task<bool> FragenAsync(Page seite, string gruppe)
        => seite.DisplayAlertAsync(gruppe.Length > 0 ? L.T("gruppe_zustimmung_titel", gruppe) : L.T("gruppe_zustimmung_titel_neu"),
            L.T("gruppe_zustimmung_text"), L.T("gruppe_zustimmung_ja"), L.T("abbrechen"));

    /// <summary>Fragt einmal nach, wenn jemand aus einer älteren App-Fassung schon in einer Gruppe ist. Lehnt er ab, bleibt
    /// es bei der Live-Position wie bisher; der Knopf in den Einstellungen holt die Zustimmung nach.</summary>
    public static async Task NachfragenAsync()
    {
        string code = GruppeLive.Code;
        if (code.Length == 0 || GruppenSpur.Zugestimmt || Einst.GruppenGefragt == code) return;
        if (await AktuelleSeite.WartenAsync() is not { } seite) return;
        Einst.GruppenGefragt = code;
        if (await FragenAsync(seite, GruppeLive.Name.Length > 0 ? GruppeLive.Name : GruppeLive.Titel) && GruppeLive.Code == code)
            GruppenSpur.Zustimmen();
    }
}
