using Point = System.Drawing.Point;

namespace AutoClick;

internal sealed class MascotFleet : IDisposable
{
    readonly Dictionary<(Guid NodeId, CancellationToken Token), Flight> flights = [];
    bool disposed;

    internal MascotRole Role { get; set; }
    internal int ActiveCount => flights.Count;

    internal void Approach(Node node, Point home, CancellationToken token, DateTime? scheduledAt = null, bool departNow = false)
    {
        if (disposed || token.IsCancellationRequested) return;
        var to = new Point(node.X, node.Y);
        var due = scheduledAt ?? node.Time;
        var remaining = due - DateTime.Now;
        if (remaining <= TimeSpan.Zero || (!departNow && remaining > Mascot.TravelTime(home, to))) return;
        var key = (node.Id, token);
        if (flights.ContainsKey(key)) return;

        var flight = Create(key, home);
        try { flight.Actor.Approach(home, to, due, token); }
        catch { Remove(key, flight); throw; }
    }

    internal void Return(Node node, Point home, CancellationToken token, bool success)
    {
        if (disposed) return;
        var key = (node.Id, token);
        flights.TryGetValue(key, out var flight);
        if (!success || token.IsCancellationRequested)
        {
            if (flight != null) Remove(key, flight);
            return;
        }

        flight ??= Create(key, home);
        try { flight.Actor.Return(flight.Home, new Point(node.X, node.Y), token); }
        catch { Remove(key, flight); throw; }
    }

    Flight Create((Guid NodeId, CancellationToken Token) key, Point home)
    {
        var flight = new Flight(new Mascot(Role), home);
        flights.Add(key, flight);
        flight.Actor.Finished += () => Remove(key, flight);
        return flight;
    }

    void Remove((Guid NodeId, CancellationToken Token) key, Flight flight)
    {
        if (flights.TryGetValue(key, out var active) && ReferenceEquals(flight, active))
            flights.Remove(key);
        flight.Actor.Dispose();
    }

    internal void HideAll()
    {
        foreach (var (key, flight) in flights.ToArray())
            Remove(key, flight);
    }

    public void Dispose()
    {
        disposed = true;
        HideAll();
    }

    sealed record Flight(Mascot Actor, Point Home);
}

