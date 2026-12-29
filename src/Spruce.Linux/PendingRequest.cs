namespace Spruce.Linux;

/// <summary>A request that may arrive (on any thread) before anything can serve it; it is then served once.</summary>
public sealed class PendingRequest
{
    private readonly object gate = new();
    private Action? handler;
    private bool waiting;

    public void Raise()
    {
        Action? run;
        lock (gate)
        {
            run = handler;
            waiting = run is null;
        }
        run?.Invoke();
    }

    public void Attach(Action serve)
    {
        bool run;
        lock (gate)
        {
            handler = serve;
            run = waiting;
            waiting = false;
        }
        if (run) serve();
    }
}
