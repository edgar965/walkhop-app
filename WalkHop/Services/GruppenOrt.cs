using System.Globalization;
using System.Text.Json;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;

namespace WalkHop;

/// <summary>Größter Ort im Umkreis von 5 km um den eigenen Standort, als Vorsatz für den Gruppen-Code. Fragt
/// gleichzeitig den Server (kennt die Einwohnerzahlen) und die Ortslisten der geladenen Regionen (gehen ohne Netz).
/// Wirft nie und fragt nie nach der Standort-Freigabe: Eine Gruppe entsteht auch ohne Ort.</summary>
public sealed class GruppenOrt
{
    internal const double UmkreisKm = 5;
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(12) };

    private readonly Task<string?> _server, _listen;

    /// <summary>Startet die Suche sofort; sie läuft, während der Name eingegeben wird.</summary>
    public GruppenOrt()
    {
        var standort = StandortAsync();
        _server = VersuchAsync(standort, VomServerAsync);
        _listen = VersuchAsync(standort, AusListenAsync);
    }

    /// <summary>Wartet höchstens so lange auf den Server, danach zählt die Ortsliste; sonst null.</summary>
    public async Task<string?> ErgebnisAsync(TimeSpan hoechstens)
    {
        await Task.WhenAny(_server, Task.Delay(hoechstens));
        if (_server.IsCompleted && await _server is { } name) return name;
        return _listen.IsCompleted ? await _listen : null;
    }

    private static async Task<string?> VersuchAsync(Task<Location?> standort, Func<double, double, Task<string?>> suche)
    {
        try { return await standort is { } ort ? await suche(ort.Latitude, ort.Longitude) : null; }
        catch (Exception ex) { Meldung.Nebenbei("Ort für den Gruppennamen", ex); return null; }
    }

    private static async Task<Location?> StandortAsync()
    {
        if (await Ortung.ErlaubnisAsync() != PermissionStatus.Granted) return null;
        return await Ortung.LetzterAsync()
               ?? await Ortung.HolenAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task<string?> VomServerAsync(double lat, double lon)
    {
        // Zwei Nachkommastellen (etwa 1 km) genügen; der genaue Standort bleibt auf dem Gerät.
        var roh = await _http.GetStringAsync(AppConfig.ApiBase + "/navi/ortsname.json"
            + "?lat=" + lat.ToString("F2", CultureInfo.InvariantCulture)
            + "&lon=" + lon.ToString("F2", CultureInfo.InvariantCulture));
        using var doc = JsonDocument.Parse(roh);
        var name = doc.RootElement.GetProperty("name").GetString();
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static Task<string?> AusListenAsync(double lat, double lon) => Task.Run(() =>
    {
        var pfade = GeocodeService.OrtslistenPfade?.Invoke() ?? new();
        return OfflineOrte.Groesster(pfade.Where(File.Exists).Select(File.ReadAllText), lat, lon, UmkreisKm);
    });
}
