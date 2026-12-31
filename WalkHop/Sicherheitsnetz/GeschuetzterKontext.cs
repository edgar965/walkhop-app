namespace WalkHop;

/// <summary>Legt das <see cref="Sicherheitsnetz"/> unter alles, was über await oder async void auf den Hauptfaden zurückkehrt.
/// Wirft eine async-void-Methode, stellt .NET den Fehler über <see cref="Post"/> dorthin zu; ohne Netz endet damit die App.
/// So stürzte sie beim zweiten Tippen auf „Schließen" im Foto ab (31.12.2026).</summary>
public sealed class GeschuetzterKontext(SynchronizationContext innen) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state)
        => innen.Post(_ => Sicherheitsnetz.Geschuetzt(() => d(state)), null);

    // Hier wartet der Aufrufer auf das Ergebnis; der Fehler gehört ihm.
    public override void Send(SendOrPostCallback d, object? state) => innen.Send(d, state);

    // Dieselbe Instanz: await erkennt nur daran, dass es schon auf dem Hauptfaden ist.
    public override SynchronizationContext CreateCopy() => this;

    public override void OperationStarted() => innen.OperationStarted();

    public override void OperationCompleted() => innen.OperationCompleted();
}
