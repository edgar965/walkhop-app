using CoreGraphics;
using Microsoft.Maui.Handlers;
using UIKit;

namespace WalkHop;

/// <summary>
/// Leiste mit „Fertig" über der iOS-Tastatur, für alle Such- und Eingabefelder der App.
/// iOS hat anders als Android keine eigene Taste zum Einklappen, und die Such-Taste ist bei
/// leerem Suchfeld gesperrt: Ohne diese Leiste bleibt die Tastatur stehen.
/// </summary>
internal static class TastaturLeiste
{
    public static void Registrieren()
    {
        SearchBarHandler.Mapper.AppendToMapping("tastatur-fertig", (handler, _) =>
        {
            if (handler.PlatformView is { } suche)
                suche.InputAccessoryView = Leiste(suche);
        });
        EntryHandler.Mapper.AppendToMapping("tastatur-fertig", (handler, _) =>
        {
            if (handler.PlatformView is { } feld)
                feld.InputAccessoryView = Leiste(feld);
        });
    }

    private static UIToolbar Leiste(UIView feld)
    {
        // Schwach merken: Das Feld hält die Leiste, die Leiste soll das Feld nicht festhalten.
        var ziel = new WeakReference<UIView>(feld);
        var fertig = new UIBarButtonItem(L.T("fertig"), UIBarButtonItemStyle.Done, (_, _) =>
        {
            if (ziel.TryGetTarget(out var f)) f.EndEditing(true);
        });
        var leiste = new UIToolbar(new CGRect(0, 0, UIScreen.MainScreen.Bounds.Width, 44))
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleWidth,
            Items = [new UIBarButtonItem(UIBarButtonSystemItem.FlexibleSpace), fertig],
        };
        return leiste;
    }
}
