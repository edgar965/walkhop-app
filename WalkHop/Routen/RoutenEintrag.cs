using System.Globalization;
using System.Text.Json.Serialization;

namespace WalkHop;

/// <summary>Was die Liste über die Route eines Tages weiß, ohne deren Punkte zu lesen; gespeichert in
/// <c>routen/uebersicht.json</c>.</summary>
public sealed record RoutenEintrag
{
    /// <summary>Selbst vergebener Name, sonst null.</summary>
    public string? Name { get; init; }

    /// <summary>Größter Ort in der Nähe des Starts, sonst null.</summary>
    public string? Ort { get; init; }

    public double Meter { get; init; }
    public int GehzeitS { get; init; }

    /// <summary>Größe der Tagesdatei, zu der <see cref="Meter"/> und <see cref="GehzeitS"/> gehören. Ist die Datei
    /// inzwischen gewachsen, wird neu gemessen.</summary>
    public long Bytes { get; init; }

    /// <summary><see cref="Fassung"/>, die auf dem Server liegt; null, wenn dort nichts liegt.</summary>
    public string? Gesendet { get; init; }

    /// <summary>Hier gelöscht, auf dem Server noch nicht.</summary>
    public bool AmServerLoeschen { get; init; }

    /// <summary>Ändert sich mit allem, was der Server wissen muss.</summary>
    [JsonIgnore]
    public string Fassung => string.Create(CultureInfo.InvariantCulture, $"{Bytes}|{Name}|{Ort}");

    [JsonIgnore]
    public bool AufServer => Gesendet != null;
}
