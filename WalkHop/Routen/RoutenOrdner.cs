using System.Globalization;
using System.Text.Json;

namespace WalkHop;

/// <summary>Die gelaufenen Routen auf dem Gerät: je Tag eine Datei (<see cref="RoutenDatei"/>) und eine Übersicht, damit
/// die Liste nicht jede Datei lesen muss. Fehlt die Übersicht oder passt sie nicht mehr, entsteht sie aus den
/// Tagesdateien neu; verloren gehen dann nur eigene Namen. Thread-sicher.
///
/// MAUI-frei, damit das Test-Projekt die Klasse einbinden kann.</summary>
public sealed class RoutenOrdner(string pfad)
{
    private const string TagFormat = "yyyy-MM-dd";
    private readonly object _sperre = new();
    private Dictionary<string, RoutenEintrag>? _uebersicht;

    private string UebersichtPfad => Path.Combine(pfad, "uebersicht.json");

    public static string TagText(DateOnly tag) => tag.ToString(TagFormat, CultureInfo.InvariantCulture);

    private string Datei(DateOnly tag) => Path.Combine(pfad, TagText(tag) + ".csv");

    public bool Hat(DateOnly tag) => File.Exists(Datei(tag));

    /// <summary>Hängt einen Wegpunkt an die Route des Tages an.</summary>
    public void Anhaengen(DateOnly tag, SpurPunkt punkt)
    {
        lock (_sperre)
        {
            Directory.CreateDirectory(pfad);
            File.AppendAllText(Datei(tag), RoutenDatei.Schreiben(punkt));
        }
    }

    /// <summary>Legt eine ganze Route ab und ersetzt eine vorhandene.</summary>
    public void Ablegen(DateOnly tag, IEnumerable<SpurPunkt> punkte)
    {
        lock (_sperre) Tauschen(Datei(tag), RoutenDatei.Schreiben(punkte));
    }

    /// <summary>Die Punkte des Tages; leer ohne Route.</summary>
    public List<SpurPunkt> Lesen(DateOnly tag)
    {
        string text;
        lock (_sperre) text = Hat(tag) ? File.ReadAllText(Datei(tag)) : "";
        return RoutenDatei.Lesen(text);
    }

    /// <summary>Alle Routen, neueste zuerst. Misst nach, was sich geändert hat, darum nicht auf dem UI-Thread.</summary>
    public List<(DateOnly Tag, RoutenEintrag Eintrag)> Liste()
    {
        lock (_sperre)
        {
            var liste = new List<(DateOnly, RoutenEintrag)>();
            if (!Directory.Exists(pfad)) return liste;
            bool neu = false;
            foreach (var datei in Directory.GetFiles(pfad, "*.csv"))
            {
                if (!DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(datei), TagFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var tag)) continue;
                var eintrag = Eintrag(tag);
                long bytes = new FileInfo(datei).Length;
                if (eintrag.Bytes != bytes)
                {
                    var (meter, zeit) = Wegteile.Messen(Wegteile.Teilen(RoutenDatei.Lesen(File.ReadAllText(datei))));
                    eintrag = eintrag with { Meter = meter, GehzeitS = zeit, Bytes = bytes };
                    Uebersicht()[TagText(tag)] = eintrag;
                    neu = true;
                }
                liste.Add((tag, eintrag));
            }
            if (neu) UebersichtSichern();
            liste.Sort((a, b) => b.Item1.CompareTo(a.Item1));
            return liste;
        }
    }

    /// <summary>Ändert Name, Ort oder Server-Stand einer Route.</summary>
    public void Aendern(DateOnly tag, Func<RoutenEintrag, RoutenEintrag> aenderung)
    {
        lock (_sperre)
        {
            Uebersicht()[TagText(tag)] = aenderung(Eintrag(tag));
            UebersichtSichern();
        }
    }

    /// <summary>Löscht die Route vom Gerät. Lag sie auf dem Server, bleibt der Tag für den nächsten Abgleich vorgemerkt.</summary>
    public void Loeschen(DateOnly tag)
    {
        lock (_sperre)
        {
            var alt = Eintrag(tag);
            File.Delete(Datei(tag));
            if (alt.AufServer || alt.AmServerLoeschen) Uebersicht()[TagText(tag)] = new RoutenEintrag { AmServerLoeschen = true };
            else Uebersicht().Remove(TagText(tag));
            UebersichtSichern();
        }
    }

    /// <summary>Tage, die auf dem Server noch zu löschen sind.</summary>
    public List<DateOnly> AmServerZuLoeschen()
    {
        lock (_sperre)
            return Uebersicht().Where(e => e.Value.AmServerLoeschen)
                .Select(e => DateOnly.ParseExact(e.Key, TagFormat, CultureInfo.InvariantCulture)).ToList();
    }

    /// <summary>Der Server hat den Tag gelöscht. Wurde seitdem weitergelaufen, bleibt die neue Route stehen.</summary>
    public void AmServerGeloescht(DateOnly tag)
    {
        lock (_sperre)
        {
            if (Hat(tag)) Uebersicht()[TagText(tag)] = Eintrag(tag) with { AmServerLoeschen = false, Gesendet = null };
            else Uebersicht().Remove(TagText(tag));
            UebersichtSichern();
        }
    }

    /// <summary>Auf dem Server liegt nichts mehr von diesem Gerät.</summary>
    public void ServerVergessen()
    {
        lock (_sperre)
        {
            foreach (var (tag, eintrag) in Uebersicht().ToList())
                if (eintrag.AmServerLoeschen && !File.Exists(Path.Combine(pfad, tag + ".csv"))) Uebersicht().Remove(tag);
                else Uebersicht()[tag] = eintrag with { Gesendet = null, AmServerLoeschen = false };
            UebersichtSichern();
        }
    }

    private RoutenEintrag Eintrag(DateOnly tag) => Uebersicht().GetValueOrDefault(TagText(tag)) ?? new RoutenEintrag();

    private Dictionary<string, RoutenEintrag> Uebersicht()
    {
        if (_uebersicht != null) return _uebersicht;
        try
        {
            if (File.Exists(UebersichtPfad))
                _uebersicht = JsonSerializer.Deserialize<Dictionary<string, RoutenEintrag>>(File.ReadAllText(UebersichtPfad));
        }
        catch (JsonException ex) { Meldung.Notiz("ROUTEN", "Übersicht unlesbar, wird neu aufgebaut: " + ex.Message); }
        return _uebersicht ??= new Dictionary<string, RoutenEintrag>();
    }

    private void UebersichtSichern() => Tauschen(UebersichtPfad, JsonSerializer.Serialize(Uebersicht()));

    // Erst daneben schreiben, dann tauschen: Ein Abbruch mittendrin lässt die alte Datei heil.
    private void Tauschen(string ziel, string text)
    {
        Directory.CreateDirectory(pfad);
        File.WriteAllText(ziel + ".neu", text);
        File.Move(ziel + ".neu", ziel, true);
    }
}
