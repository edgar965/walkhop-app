using BruTile;
using BruTile.Predefined;
using Mapsui.Tiling.Layers;

namespace WalkHop;

/// <summary>Grobe Grundkarte ganz unten auf jeder Karte: zeigt auch ohne Internet und ohne geladene Region,
/// wo man ist. Sobald Kacheln der gewählten Karte da sind, verdecken sie sie.</summary>
public static class EuropaKarte
{
    private const string Name = "Europa";

    private static readonly Lazy<EuropaDaten> _daten = new(() =>
    {
        using var s = typeof(EuropaKarte).Assembly.GetManifestResourceStream("europakarte.dat")
            ?? throw new InvalidOperationException("europakarte.dat fehlt in der App");
        return EuropaDaten.Lies(s);
    });

    private sealed class Quelle : ITileSource
    {
        private readonly Lazy<EuropaZeichner> _zeichner;

        public Quelle(bool dunkel) => _zeichner = new(() => new EuropaZeichner(_daten.Value, dunkel));

        public ITileSchema Schema { get; } = new GlobalSphericalMercator(YAxis.OSM, 0, 16, EuropaKarte.Name);
        public string Name => EuropaKarte.Name;
        public Attribution Attribution { get; } = new("Natural Earth");

        public Task<byte[]?> GetTileAsync(TileInfo t) => Task.Run<byte[]?>(() =>
        {
            try { return _zeichner.Value.Png(t.Index.Level, t.Index.Col, t.Index.Row); }
            catch (Exception ex) { Meldung.Notiz("EUROPAKARTE", ex.Message); return null; }
        });
    }

    private static readonly Quelle _hell = new(false), _dunkel = new(true);

    public static TileLayer Ebene(Kartenmodus m)
    {
        bool dunkel = m == Kartenmodus.Dunkel;
        return new TileLayer(dunkel ? _dunkel : _hell) { Name = Name, Tag = dunkel };
    }

    /// <summary>Tauscht die Basiskarte an ihrem Platz und, beim Wechsel hell/dunkel, auch die Grundkarte.</summary>
    public static TileLayer BasisTauschen(Mapsui.Map karte, TileLayer alt, Kartenmodus m)
    {
        var neu = new TileLayer(MapQuellen.Quelle(m)) { Name = "Basis" };
        Tausche(karte, alt, neu);
        if (karte.Layers.FirstOrDefault(l => l.Name == Name) is TileLayer grund
            && !Equals(grund.Tag, m == Kartenmodus.Dunkel))
            Tausche(karte, grund, Ebene(m));
        karte.RefreshGraphics();
        return neu;
    }

    private static void Tausche(Mapsui.Map karte, TileLayer alt, TileLayer neu)
    {
        int platz = Math.Max(0, karte.Layers.ToList().IndexOf(alt));
        karte.Layers.Remove(alt);
        karte.Layers.Insert(platz, neu);
        alt.Dispose();   // sonst bleibt der Kachelspeicher der alten Ebene liegen
    }
}
