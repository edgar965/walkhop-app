using System.Net;
using Xunit;

namespace WalkHop.Tests;

/// <summary>Kopie der letzten Serverantwort: Server geht vor, ohne Netz springt die Kopie ein.</summary>
public sealed class SicherungTests : IDisposable
{
    private readonly string _ordner = Path.Combine(AppContext.BaseDirectory, "sicherung-" + Guid.NewGuid().ToString("N"));
    private string Datei => Path.Combine(_ordner, "liste.json");

    public SicherungTests() => Directory.CreateDirectory(_ordner);
    public void Dispose() => Directory.Delete(_ordner, true);

    private sealed class Server(Func<HttpResponseMessage> antwort) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) => Task.FromResult(antwort());
    }

    private static HttpClient Antwortet(string text) =>
        new(new Server(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) }));
    private static HttpClient Funkloch() => new(new Server(() => throw new HttpRequestException("Connection failure")));

    [Fact]
    public async Task Server_erreichbar_geht_vor_Kopie()
    {
        var s = new Sicherung(Datei);
        s.Merken("alt");
        Assert.Equal(("neu", false), await s.HolenAsync(Antwortet("neu"), "http://test/"));
    }

    [Fact]
    public async Task Funkloch_liefert_die_zuletzt_gemerkte_Antwort()
    {
        var s = new Sicherung(Datei);
        s.Merken("eins");
        s.Merken("zwei");
        Assert.Equal(("zwei", true), await s.HolenAsync(Funkloch(), "http://test/"));
        Assert.False(File.Exists(Datei + ".neu"));
    }

    [Fact]
    public async Task Funkloch_ohne_Kopie_meldet_den_Fehler() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => new Sicherung(Datei).HolenAsync(Funkloch(), "http://test/"));
}
