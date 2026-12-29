using System.Collections.Concurrent;

namespace Spruce.Linux.Tests.Workspace;

/// <summary>Runs async view-model code with every continuation on the calling thread, as on the UI thread.</summary>
internal static class OneThread
{
    private sealed class Queue : SynchronizationContext
    {
        public readonly BlockingCollection<(SendOrPostCallback Work, object? State)> Items = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            if (!Items.IsAddingCompleted) Items.Add((d, state));
        }
    }

    public static void Run(Func<Task> body)
    {
        var previous = SynchronizationContext.Current;
        var queue = new Queue();
        SynchronizationContext.SetSynchronizationContext(queue);
        try
        {
            var task = body();
            task.ContinueWith(_ => queue.Items.CompleteAdding(), TaskScheduler.Default);
            foreach (var (work, state) in queue.Items.GetConsumingEnumerable()) work(state);
            task.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
