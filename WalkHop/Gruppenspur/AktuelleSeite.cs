namespace WalkHop;

/// <summary>Die Seite, die gerade zu sehen ist. Beim Kaltstart gibt es sie erst nach einem Moment; ein Dialog davor ginge
/// verloren.</summary>
internal static class AktuelleSeite
{
    /// <summary>Wartet bis zu 6 Sekunden auf eine Seite, die einen Dialog zeigen kann; sonst null.</summary>
    public static async Task<Page?> WartenAsync()
    {
        for (int i = 0; i < 60; i++)
        {
            var fenster = Application.Current?.Windows is { Count: > 0 } w ? w[0] : null;
            if ((Shell.Current?.CurrentPage ?? fenster?.Page) is { Handler: not null } seite) return seite;
            await Task.Delay(100);
        }
        return null;
    }
}
