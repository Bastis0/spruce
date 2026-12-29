namespace Spruce.Linux.Platform;

/// <summary>
/// Keeps Spruce's shortcuts quiet while one of its keys is being written and for a second after: the keys just chosen
/// may still be held down and would start a capture at once.
/// </summary>
internal sealed class KeyGate(Func<long>? clock = null)
{
    private readonly Func<long> now = clock ?? (() => Environment.TickCount64);
    private int holding;
    private long until = long.MinValue;

    public bool Closed => Volatile.Read(ref holding) > 0 || now() < Volatile.Read(ref until);

    public async Task<T> HoldAsync<T>(Func<Task<T>> write)
    {
        Interlocked.Increment(ref holding);
        try { return await write(); }
        finally
        {
            Volatile.Write(ref until, now() + 1000);
            Interlocked.Decrement(ref holding);
        }
    }
}
