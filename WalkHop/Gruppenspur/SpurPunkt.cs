namespace WalkHop;

/// <summary>Ein Punkt der Gruppenspur, Zeit in Unix-Sekunden. <paramref name="NachFahrt"/>: davor lag eine Autofahrt;
/// der Server zieht dorthin keine Linie und zählt die Strecke nicht.</summary>
public readonly record struct SpurPunkt(long Zeit, double Lat, double Lon, bool NachFahrt = false);
