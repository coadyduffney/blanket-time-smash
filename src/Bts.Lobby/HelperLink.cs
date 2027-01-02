using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;

namespace Bts.Lobby;

/// <summary>
/// Carries messages between the game and its helper, in order and without ever making the caller wait. Only programs of
/// the same user on the same PC can use it.
/// </summary>
public sealed class HelperLink
{
    /// <summary>Anything longer is not one of ours.</summary>
    private const int MaxLength = 1 << 20;

    private const int ConnectMs = 5000;

    private readonly ConcurrentQueue<byte[]> _inbox = new();
    private readonly BlockingCollection<byte[]> _outbox = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly AutoResetEvent _news = new(initialState: false);
    private readonly ShortWait _newsWait;
    private readonly PipeStream _pipe;
    private volatile bool _isClosed;

    private HelperLink(PipeStream pipe, Func<CancellationToken, Task> connect)
    {
        _pipe = pipe;
        _newsWait = new ShortWait(_news);
        new Thread(() => Read(connect)) { IsBackground = true, Name = "Helper link, reading" }.Start();
    }

    /// <summary>Whether the other side is gone. Messages that came before that can still be taken.</summary>
    public bool IsClosed => _isClosed;

    /// <summary>A name that no other link has.</summary>
    public static string NewName() => $"bts-{Guid.NewGuid():N}";

    /// <summary>Waits for the helper in the background. Messages can already be sent.</summary>
    public static HelperLink Listen(string name)
    {
        var pipe = new NamedPipeServerStream(
            name, PipeDirection.InOut, maxNumberOfServerInstances: 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        return new HelperLink(pipe, pipe.WaitForConnectionAsync);
    }

    public static HelperLink Connect(string name)
    {
        var pipe = new NamedPipeClientStream(
            ".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        return new HelperLink(pipe, stop => pipe.ConnectAsync(ConnectMs, stop));
    }

    public void Send(byte[] message)
    {
        if (!_isClosed)
            _outbox.Add(message);
    }

    public bool TryTake([MaybeNullWhen(false)] out byte[] message) => _inbox.TryDequeue(out message);

    /// <summary>Waits until something arrives or the link closes, but no longer than this.</summary>
    public void WaitForNews(int ms) => _newsWait.Wait(ms);

    /// <summary>Closes at once. What was not sent yet is lost.</summary>
    public void Abort() => _stop.Cancel();

    private void Read(Func<CancellationToken, Task> connect)
    {
        try
        {
            connect(_stop.Token).GetAwaiter().GetResult();
            new Thread(Write) { IsBackground = true, Name = "Helper link, writing" }.Start();
            var header = new byte[sizeof(int)];
            while (true)
            {
                Fill(header);
                var length = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (length is < 0 or > MaxLength)
                    break;

                var message = new byte[length];
                Fill(message);
                _inbox.Enqueue(message);
                _news.Set();
            }
        }
        catch (Exception exception) when (IsEnd(exception))
        {
            // The other side is gone, or this one does not want to go on.
        }

        _isClosed = true;
        _stop.Cancel();
        _pipe.Dispose();
        _news.Set();
    }

    private void Fill(byte[] buffer) => _pipe.ReadExactlyAsync(buffer, _stop.Token).AsTask().GetAwaiter().GetResult();

    private void Write()
    {
        try
        {
            foreach (var message in _outbox.GetConsumingEnumerable(_stop.Token))
            {
                // In one piece, which wakes the other side only once.
                var data = new byte[sizeof(int) + message.Length];
                BinaryPrimitives.WriteInt32LittleEndian(data, message.Length);
                message.CopyTo(data, sizeof(int));
                _pipe.WriteAsync(data, _stop.Token).AsTask().GetAwaiter().GetResult();
            }
        }
        catch (Exception exception) when (IsEnd(exception))
        {
            _stop.Cancel();
        }
    }

    private static bool IsEnd(Exception exception) =>
        exception is IOException or OperationCanceledException or ObjectDisposedException or TimeoutException
            or UnauthorizedAccessException or InvalidOperationException;
}
