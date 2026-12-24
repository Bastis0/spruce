using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Spruce.App;

/// <summary>
/// One running Spruce per exe folder: a named event is the gate, a named pipe carries the
/// command line of later starts to the running instance. Two portable copies in different
/// folders get different names and run side by side.
/// </summary>
public static class SingleInstance
{
    private static readonly string Suffix = ComputeSuffix();
    private static readonly string GateName = @"Local\Spruce.Gate." + Suffix;
    private static readonly string PipeName = "Spruce.Pipe." + Suffix;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(2);

    private static EventWaitHandle? gate;
    private static CancellationTokenSource? cancel;

    /// <summary>
    /// Raised on the WPF UI thread (Application.Current.Dispatcher) with the arguments of a later
    /// start, one argument per line. Subscribers may open windows directly. Subscriber exceptions are logged.
    /// </summary>
    public static event Action<string>? MessageReceived;

    /// <summary>
    /// True when this process is the first instance (handle is then the gate and the process listens
    /// for messages from later starts); false with a null handle otherwise.
    /// </summary>
    public static bool TryAcquire(out EventWaitHandle? handle)
    {
        var created = new EventWaitHandle(false, EventResetMode.AutoReset, GateName, out var createdNew);
        if (!createdNew)
        {
            created.Dispose();
            handle = null;
            return false;
        }

        handle = gate = created;
        cancel = new CancellationTokenSource();
        var token = cancel.Token;
        _ = Task.Run(() => ListenAsync(token));
        return true;
    }

    /// <summary>Hands the arguments of this start (one per line, may be empty) to the running instance. Failure is silent.</summary>
    public static void Signal(string argument)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(2000);
            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            writer.Write(argument);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // the running instance is gone or busy; nothing to do for a second start
        }
    }

    /// <summary>Gives up the gate and stops listening. Safe to call when nothing was acquired.</summary>
    public static void Release()
    {
        cancel?.Cancel();
        gate?.Dispose();
        gate = null;
    }

    private static async Task ListenAsync(CancellationToken token)
    {
        var failures = 0;
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(token).ConfigureAwait(false);

                using var readLimit = CancellationTokenSource.CreateLinkedTokenSource(token);
                readLimit.CancelAfter(ReadTimeout);
                using var reader = new StreamReader(server, Encoding.UTF8);
                var message = await reader.ReadToEndAsync(readLimit.Token).ConfigureAwait(false);
                failures = 0;
                Raise(message);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or UnauthorizedAccessException)
            {
                failures++;
                if (failures == 1) AppLog.Error("Einzelinstanz-Kanal gestört", ex);
                var delay = TimeSpan.FromMilliseconds(Math.Min(100 * Math.Pow(2, Math.Min(failures, 6)), 5000));
                try
                {
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private static void Raise(string message)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        dispatcher.BeginInvoke(() =>
        {
            try
            {
                MessageReceived?.Invoke(message);
            }
            catch (Exception ex)
            {
                AppLog.Error("Fehler beim Verarbeiten einer Nachricht der zweiten Instanz", ex);
            }
        });
    }

    private static string ComputeSuffix()
    {
        var dir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\', '/').ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dir)))[..16];
    }
}
