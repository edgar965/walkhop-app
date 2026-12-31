using SQLite;

namespace WalkHop;

/// <summary>Eine geöffnete Kartendatei im Format MBTiles: SQLite mit einer Zeile je Kachel, Zeilen von Süden gezählt.</summary>
public sealed class KartenDatei : IDisposable
{
    private readonly SQLiteConnection _db;
    private readonly int _von, _bis;
    private bool _zu;

    public KartenDatei(string pfad)
    {
        _db = new SQLiteConnection(pfad, SQLiteOpenFlags.ReadOnly | SQLiteOpenFlags.FullMutex);
        _von = Stufe("minzoom");
        _bis = Stufe("maxzoom");
    }

    /// <summary>null, wenn die Kachel nicht in dieser Datei steht oder die Datei schon geschlossen ist.</summary>
    /// <param name="y">Zeile von Norden gezählt, wie bei OpenStreetMap.</param>
    public byte[]? Kachel(int z, int x, int y)
    {
        if (z < _von || z > _bis) return null;
        lock (_db)
            return _zu ? null : _db.ExecuteScalar<byte[]>(
                "select tile_data from tiles where zoom_level=? and tile_column=? and tile_row=?", z, x, (1 << z) - 1 - y);
    }

    public void Dispose()
    {
        lock (_db)
        {
            _zu = true;
            _db.Dispose();
        }
    }

    private int Stufe(string name) =>
        int.Parse(_db.ExecuteScalar<string>("select value from metadata where name=?", name));
}
