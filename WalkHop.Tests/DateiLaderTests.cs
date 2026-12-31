using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Große Dateien: weiter an derselben Stelle, geprüft, nie halb am Ziel.</summary>
public sealed class DateiLaderTests : IDisposable
{
    private readonly string _ordner = Directory.CreateDirectory(
        Path.Combine(AppContext.BaseDirectory, "lader_" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly byte[] _daten = Enumerable.Range(0, 1000).Select(i => (byte)(i * 7)).ToArray();

    private string Ziel => Path.Combine(_ordner, "karte.mbtiles");
    private string Summe => Convert.ToHexString(SHA256.HashData(_daten));

    public void Dispose() => Directory.Delete(_ordner, true);

    // Liefert je Anfrage höchstens so viele Bytes und bricht dann ab.
    private sealed class Server(byte[] daten, int jeAnfrage, bool kannWeiter = true) : HttpMessageHandler
    {
        public readonly List<long?> Ab = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            long? ab = a.Headers.Range?.Ranges.Single().From;
            Ab.Add(ab);
            if (jeAnfrage == 0) throw new HttpRequestException("kein Netz");
            int von = kannWeiter ? (int)(ab ?? 0) : 0;
            var antwort = new HttpResponseMessage(von > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(daten, von, Math.Min(jeAnfrage, daten.Length - von)),
            };
            if (von > 0) antwort.Content.Headers.ContentRange = new ContentRangeHeaderValue(von, daten.Length - 1, daten.Length);
            return Task.FromResult(antwort);
        }
    }

    private static DateiLader Lader(Server s) => new(new HttpClient(s), TimeSpan.FromSeconds(5), TimeSpan.Zero);

    private Task Holen(Server s) => Lader(s).HolenAsync("https://example.org/k", Ziel, _daten.Length, Summe);

    [Fact]
    public async Task Nach_jedem_Abbruch_geht_es_an_derselben_Stelle_weiter()
    {
        var s = new Server(_daten, 150);   // sieben Anfragen, mehr als die erlaubten Fehlversuche ohne Fortschritt
        await Holen(s);
        Assert.Equal(new long?[] { null, 150, 300, 450, 600, 750, 900 }, s.Ab);
        Assert.Equal(_daten, File.ReadAllBytes(Ziel));
        Assert.False(File.Exists(Ziel + DateiLader.TeilEndung));
    }

    [Fact]
    public async Task Angefangenes_von_frueher_wird_weitergeladen()
    {
        File.WriteAllBytes(Ziel + DateiLader.TeilEndung, _daten[..400]);
        var s = new Server(_daten, 1000);
        await Holen(s);
        Assert.Equal(new long?[] { 400 }, s.Ab);
        Assert.Equal(_daten, File.ReadAllBytes(Ziel));
    }

    [Fact]
    public async Task Server_ohne_Teilabruf_schickt_die_Datei_von_vorn()
    {
        File.WriteAllBytes(Ziel + DateiLader.TeilEndung, _daten[..400]);
        await Holen(new Server(_daten, 1000, kannWeiter: false));
        Assert.Equal(_daten, File.ReadAllBytes(Ziel));
    }

    [Fact]
    public async Task Ohne_Netz_bleibt_das_Angefangene_liegen()
    {
        File.WriteAllBytes(Ziel + DateiLader.TeilEndung, _daten[..400]);
        var s = new Server(_daten, 0);
        await Assert.ThrowsAsync<HttpRequestException>(() => Holen(s));
        Assert.Equal(4, s.Ab.Count);
        Assert.False(File.Exists(Ziel));
        Assert.Equal(400, new FileInfo(Ziel + DateiLader.TeilEndung).Length);
    }

    [Fact]
    public async Task Falsche_Pruefsumme_ergibt_keine_Karte_und_keinen_Rest()
    {
        var falsch = _daten.ToArray();
        falsch[500]++;
        await Assert.ThrowsAsync<InvalidDataException>(() => Holen(new Server(falsch, 1000)));
        Assert.Empty(Directory.GetFiles(_ordner));
    }
}
