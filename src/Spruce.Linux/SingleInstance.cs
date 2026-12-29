using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Spruce.Linux;

/// <summary>One running Spruce per program folder; a second start tells the first one to capture and leaves.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly FileStream holder;
    private readonly Socket listener;
    private readonly string socketPath;

    private SingleInstance(FileStream holder, Socket listener, string socketPath)
    {
        this.holder = holder;
        this.listener = listener;
        this.socketPath = socketPath;
    }

    // hashed: a socket path must stay short, a program folder need not
    private static string Stem(string runtimeDir, string programDir) => Path.Combine(
        runtimeDir, "spruce-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(programDir)), 0, 8));

    public static string SocketPath(string runtimeDir, string programDir) => Stem(runtimeDir, programDir) + ".sock";

    /// <summary>Null when another instance holds the folder; it has then been sent the message.</summary>
    public static IDisposable? TryAcquire(string runtimeDir, string programDir, Action<string> onMessage)
    {
        var path = SocketPath(runtimeDir, programDir);
        var endpoint = new UnixDomainSocketEndPoint(path);
        FileStream holder;
        try
        {
            // the lock decides, not the socket file: that one survives a killed process
            holder = new FileStream(Stem(runtimeDir, programDir) + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            Send(endpoint);
            return null;
        }

        File.Delete(path);
        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(endpoint);
        listener.Listen();
        _ = ListenAsync(listener, onMessage);
        return new SingleInstance(holder, listener, path);
    }

    private static void Send(UnixDomainSocketEndPoint endpoint)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                socket.Connect(endpoint);
                socket.Send("capture"u8);
                return;
            }
            catch (SocketException) { Thread.Sleep(100); } // the first one is still starting
        }
        AppLog.Write("Die laufende Instanz antwortet nicht.");
    }

    private static async Task ListenAsync(Socket listener, Action<string> onMessage)
    {
        var buffer = new byte[64];
        while (true)
        {
            try
            {
                using var client = await listener.AcceptAsync();
                var length = 0;
                for (int read; length < buffer.Length && (read = await client.ReceiveAsync(buffer.AsMemory(length))) > 0;) length += read;
                if (length > 0) onMessage(Encoding.UTF8.GetString(buffer, 0, length));
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.OperationAborted) { return; }
            catch (Exception ex) { AppLog.Error("Zweiter Start", ex); }
        }
    }

    public void Dispose()
    {
        listener.Dispose();
        File.Delete(socketPath);
        holder.Dispose();
    }
}
