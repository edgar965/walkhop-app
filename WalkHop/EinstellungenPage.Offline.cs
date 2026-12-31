using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace WalkHop;

// Gespeicherte Offline-Karten: eine Farbe je Zustand (überall gleich) und zu jeder Karte ein Löschknopf
// (Edgars Wunsch, 28.12.2026).
public partial class EinstellungenPage
{
    private enum KartenStand { NichtGeladen, Unvollstaendig, Geladen }

    private static Color FarbeFuer(KartenStand stand) => Color.FromArgb(stand switch
    {
        KartenStand.Geladen => "#dcfce7",
        KartenStand.Unvollstaendig => "#fef3c7",
        _ => "#f1f5f9",
    });

    // Zeile einer Karte. tippen = null: nichts zu laden; loeschen = null: nichts zu löschen.
    private static Border Kartenzeile(string titel, string unter, KartenStand stand, Action? tippen, Action? loeschen)
    {
        var texte = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        texte.Add(new Label
        {
            Text = titel, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0f172a"),
        });
        if (unter.Length > 0)
            texte.Add(new Label { Text = unter, FontSize = 12, TextColor = Color.FromArgb("#475569") });
        if (tippen != null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => tippen();
            texte.GestureRecognizers.Add(tap);
        }

        var inhalt = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
        };
        inhalt.Add(texte, 0);
        if (loeschen != null)
        {
            var knopf = new Border
            {
                BackgroundColor = Colors.White, Stroke = Color.FromArgb("#e2231a"), StrokeThickness = 1,
                Padding = new Thickness(12, 10), VerticalOptions = LayoutOptions.Center,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                Content = new Label
                {
                    Text = L.T("offline_loeschen_btn"), FontSize = 13, FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#e2231a"),
                },
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => loeschen();
            knopf.GestureRecognizers.Add(tap);
            inhalt.Add(knopf, 1);
        }
        return new Border
        {
            BackgroundColor = FarbeFuer(stand), StrokeThickness = 0, Padding = new Thickness(14, 12),
            StrokeShape = new RoundRectangle { CornerRadius = 10 }, Content = inhalt,
        };
    }

    // „Meine Offline-Karten“: alle gespeicherten Regionen und Touren.
    private void PaketeAnzeigen()
    {
        if (OfflinePaketeBox == null) return;
        OfflinePaketeBox.Children.Clear();
        var pakete = OfflinePakete.Laden();
        if (pakete.Count == 0)
        {
            OfflinePaketeBox.Children.Add(new Label
            {
                Text = L.T("offline_pakete_leer"), FontSize = 14, TextColor = Color.FromArgb("#475569"),
            });
            return;
        }
        foreach (var p in pakete)
            OfflinePaketeBox.Children.Add(Kartenzeile((p.IstTour ? "🥾 " : "🗺 ") + p.Name,
                p.Unvollstaendig && p.Kacheln == 0 ? L.T("offline_paket_angefangen")
                    : L.T("offline_paket_detail", p.Kacheln, p.Fotos) + " · " + (p.Gebiet == null ? $"~{StufenWahl.Megabyte(p.Bytes)} MB"
                        : L.T("region_stufe_mb", p.Gebiet.MaxZoom, StufenWahl.Megabyte(p.Bytes))),
                p.Unvollstaendig ? KartenStand.Unvollstaendig : KartenStand.Geladen,
                null, () => _ = KarteLoeschenAsync(p.Id, p.Name)));
    }

    private async Task KarteLoeschenAsync(string id, string name, KartenRegion? region = null)
    {
        if (_laedtOffline) return;
        _laedtOffline = true;   // kein Download und kein zweites Löschen gleichzeitig
        bool ja = false;
        try
        {
            ja = await DisplayAlertAsync(L.T("offline_loeschen_titel"), L.T("offline_loeschen_frage", name),
                L.T("offline_loeschen_ja"), L.T("abbrechen"));
            if (!ja) return;
            if (!await OfflineLoeschen.LoeschenAsync(id, region))
                await DisplayAlertAsync(name, L.T("offline_loeschen_netz"), L.T("ok"));
        }
        catch (Exception ex) { Debug.WriteLine(ex); Meldung.Fehler("Offline-Karte löschen", ex); }
        finally
        {
            _laedtOffline = false;
            if (ja)   // nach „Abbrechen“ hat sich nichts geändert
            {
                CacheGroesseAnzeigen();
                if (RegionenBox.IsVisible) await RegionenAnzeigenAsync();
            }
        }
    }
}
