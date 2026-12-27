using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace WalkHop;

/// <summary>Valhalla auf dem iPhone, angebunden über native/walkhop_valhalla.cpp (statisch eingebunden,
/// gebaut von tools/valhalla_ios.sh). Aufrufe nacheinander: das sichert <see cref="GeraeteRouting"/>.</summary>
public sealed class ValhallaGeraet : IRoutenRechner
{
    private IntPtr _rechner;

    private ValhallaGeraet(IntPtr rechner) => _rechner = rechner;

    public static void Registrieren() => GeraeteRouting.Fabrik = Oeffne;

    private static IRoutenRechner? Oeffne(string tarPfad)
    {
        ValhallaZeitzonen.Bereitstellen();
        var konfig = Path.Combine(Path.GetDirectoryName(tarPfad)!, "valhalla.json");
        File.WriteAllText(konfig, Konfiguration(tarPfad));
        var zeiger = Neu(konfig);
        if (zeiger != IntPtr.Zero) return new ValhallaGeraet(zeiger);
        Meldung.Notiz("ROUTING", "Valhalla konnte das Straßennetz nicht öffnen: " + Path.GetFileName(tarPfad));
        return null;
    }

    // Vorgaben von valhalla-mobile (native/valhalla.json); nur die Pfade gehören uns.
    private static string Konfiguration(string tarPfad)
    {
        using var quelle = typeof(ValhallaGeraet).Assembly.GetManifestResourceStream("valhalla.json")
            ?? throw new InvalidOperationException("valhalla.json fehlt in der App");
        var konfig = JsonNode.Parse(quelle)!;
        var netz = konfig["mjolnir"]!;
        netz["tile_extract"] = tarPfad;
        foreach (var name in new[] { "tile_dir", "admin", "timezone", "traffic_extract", "transit_dir", "landmarks" })
            netz[name] = "";
        konfig["additional_data"]!["elevation"] = "";
        return konfig.ToJsonString();
    }

    public string? Route(string anfrage) => Text(RouteNativ(_rechner, anfrage));

    public string? Trace(string anfrage) => Text(TraceNativ(_rechner, anfrage));

    public void Dispose()
    {
        if (_rechner == IntPtr.Zero) return;
        Weg(_rechner);
        _rechner = IntPtr.Zero;
    }

    private static string? Text(IntPtr zeiger)
    {
        if (zeiger == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUTF8(zeiger); }
        finally { Frei(zeiger); }
    }

    [DllImport("__Internal", EntryPoint = "walkhop_valhalla_neu")]
    private static extern IntPtr Neu([MarshalAs(UnmanagedType.LPUTF8Str)] string konfigPfad);

    [DllImport("__Internal", EntryPoint = "walkhop_valhalla_weg")]
    private static extern void Weg(IntPtr rechner);

    [DllImport("__Internal", EntryPoint = "walkhop_valhalla_route")]
    private static extern IntPtr RouteNativ(IntPtr rechner, [MarshalAs(UnmanagedType.LPUTF8Str)] string anfrage);

    [DllImport("__Internal", EntryPoint = "walkhop_valhalla_trace")]
    private static extern IntPtr TraceNativ(IntPtr rechner, [MarshalAs(UnmanagedType.LPUTF8Str)] string anfrage);

    [DllImport("__Internal", EntryPoint = "walkhop_valhalla_frei")]
    private static extern void Frei(IntPtr text);
}
