using System.Buffers;
using System.Collections.Concurrent;
using System.Net.Sockets;
using C = ClientPackets;

namespace Client.Core.Net;

public interface IGameTransport : IDisposable
{
    bool IsConnected { get; }
    long BytesSent { get; }
    long BytesReceived { get; }

    event Action? Connected;
    event Action<string>? Disconnected;
    event Action<string>? Error;

    void Connect(string host, int port);
    void Disconnect(string reason = "client requested");
    void Enqueue(Packet packet);
    void DrainReceived(Action<Packet> onPacket, long nowMs, long keepAliveIntervalMs = 2000);
}

public sealed class GameConnection : IGameTransport
{
    private const int InitialReceiveBufferSize = 16 * 1024;
    private const int MaxReceiveBufferSize = 256 * 1024;

    private readonly object _sync = new();
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Thread? _ioThread;

    private readonly ConcurrentQueue<Packet> _receiveQueue = new();
    private readonly ConcurrentQueue<Packet> _sendQueue = new();

    private volatile bool _connected;
    private long _lastKeepAliveMs;
    private long _bytesSent;
    private long _bytesReceived;
    private bool _disposed;

    public bool IsConnected => _connected;
    public long BytesSent => Interlocked.Read(ref _bytesSent);
    public long BytesReceived => Interlocked.Read(ref _bytesReceived);

    public event Action? Connected;
    public event Action<string>? Disconnected;
    public event Action<string>? Error;

    public void Connect(string host, int port)
    {
        Disconnect("reconnecting");

        lock (_sync)
        {
            if (_disposed) return;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _ioThread = new Thread(() => RunIoLoop(host, port, token))
            {
                IsBackground = true,
                Name = "ClientCore.NetIO"
            };
            _ioThread.Start();
        }
    }

    public void Disconnect(string reason = "client requested")
    {
        bool wasConnected;
        CancellationTokenSource? cts;
        TcpClient? client;

        lock (_sync)
        {
            wasConnected = _connected;
            _connected = false;
            cts = _cts;
            _cts = null;
            client = _client;
            _client = null;
            _stream = null;
        }

        try { cts?.Cancel(); } catch { }
        try { client?.Close(); } catch { }
        try { client?.Dispose(); } catch { }
        try { cts?.Dispose(); } catch { }

        while (_sendQueue.TryDequeue(out _)) { }

        if (wasConnected)
            Disconnected?.Invoke(reason);
    }

    public void Enqueue(Packet packet)
    {
        if (packet == null || !_connected) return;
        _sendQueue.Enqueue(packet);
    }

    public void DrainReceived(Action<Packet> onPacket, long nowMs, long keepAliveIntervalMs = 2000)
    {
        while (_receiveQueue.TryDequeue(out var packet))
        {
            onPacket(packet);
        }

        if (_connected && nowMs - _lastKeepAliveMs >= keepAliveIntervalMs)
        {
            _lastKeepAliveMs = nowMs;
            Enqueue(new C.KeepAlive { Time = nowMs });
        }

        FlushOutgoing();
    }

    private void FlushOutgoing()
    {
        if (!_connected || _sendQueue.IsEmpty) return;

        NetworkStream? stream;
        lock (_sync)
        {
            stream = _stream;
        }
        if (stream == null) return;

        using var batch = new MemoryStream(1024);
        int sentCount = 0;
        while (sentCount < 128 && _sendQueue.TryDequeue(out var packet))
        {
            try
            {
                packet.WritePacketTo(batch);
                sentCount++;
            }
            catch (Exception ex)
            {
                Error?.Invoke($"Packet encode error ({packet.GetType().Name}): {ex.Message}");
            }
        }

        if (batch.Length == 0) return;

        try
        {
            if (batch.TryGetBuffer(out var segment) && segment.Array != null)
            {
                stream.Write(segment.Array, segment.Offset, segment.Count);
                Interlocked.Add(ref _bytesSent, segment.Count);
            }
        }
        catch (Exception ex)
        {
            Error?.Invoke($"Send error: {ex.Message}");
            Disconnect("send failed");
        }
    }

    private void RunIoLoop(string host, int port, CancellationToken token)
    {
        Packet.IsServer = false;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(InitialReceiveBufferSize);
        int buffered = 0;

        try
        {
            var tcp = new TcpClient { NoDelay = true };
            tcp.Connect(host, port);
            var stream = tcp.GetStream();

            lock (_sync)
            {
                if (token.IsCancellationRequested || _disposed)
                {
                    tcp.Close();
                    return;
                }
                _client = tcp;
                _stream = stream;
                _connected = true;
            }

            Connected?.Invoke();

            while (!token.IsCancellationRequested && _connected)
            {
                if (buffered == buffer.Length)
                {
                    if (buffer.Length >= MaxReceiveBufferSize)
                    {
                        Error?.Invoke("Receive buffer overflow");
                        break;
                    }
                    byte[] grown = ArrayPool<byte>.Shared.Rent(Math.Min(buffer.Length * 2, MaxReceiveBufferSize));
                    Buffer.BlockCopy(buffer, 0, grown, 0, buffered);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = grown;
                }

                int read = stream.Read(buffer, buffered, buffer.Length - buffered);
                if (read <= 0)
                    break;

                Interlocked.Add(ref _bytesReceived, read);
                buffered += read;

                int offset = 0;
                while (buffered - offset >= 4)
                {
                    if (!Packet.TryReceivePacket(buffer, offset, buffered - offset, out int consumed, out var packet))
                    {
                        if (consumed > 0)
                            offset += consumed;
                        break;
                    }

                    offset += consumed;
                    if (packet != null)
                        _receiveQueue.Enqueue(packet);
                }

                if (offset > 0)
                {
                    int remaining = buffered - offset;
                    if (remaining > 0)
                        Buffer.BlockCopy(buffer, offset, buffer, 0, remaining);
                    buffered = remaining;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                Error?.Invoke($"Receive error: {ex.Message}");
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            Disconnect("connection closed");
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Disconnect("disposed");
    }
}
