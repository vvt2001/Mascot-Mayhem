using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Game.Net;

/// <summary>One end of a connection that carries whole messages, in order. Nothing here ever waits.</summary>
public abstract class Link
{
    protected readonly ConcurrentQueue<byte[]> Came = new();
    protected volatile bool Shut;

    /// <summary>False when the other side is gone and everything it said has been taken.</summary>
    public bool Open => !Shut || !Came.IsEmpty;
    public bool TryTake(out byte[] message) => Came.TryDequeue(out message!);
    public abstract void Send(byte[] message);
    /// <summary>What has been sent still arrives.</summary>
    public abstract void Close();
}

/// <summary>For the host's own player, who sits in the same program and is treated like everybody else.</summary>
public sealed class Pipe : Link
{
    private Pipe _other = null!;

    public static (Pipe, Pipe) Pair()
    {
        var a = new Pipe();
        var b = new Pipe { _other = a };
        a._other = b;
        return (a, b);
    }

    public override void Send(byte[] message) { if (!Shut) _other.Came.Enqueue(message); }
    public override void Close() => Shut = _other.Shut = true;
}

/// <summary>Over the network. Reading and writing go on in the background.</summary>
public sealed class TcpLink : Link
{
    /// <summary>Somebody who sends more than this at once, or takes nothing for so long, is cut off.</summary>
    private const int MostWaiting = 20_000;
    private readonly Socket _socket;
    private readonly Channel<byte[]> _out = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private int _unsent;
    private readonly Task _writing;

    public TcpLink(Socket socket)
    {
        _socket = socket;
        _socket.NoDelay = true;   // an order must not wait for company
        _ = Task.Run(Read);
        _writing = Task.Run(Write);
    }

    public override void Send(byte[] message)
    {
        if (Shut) return;
        if (Interlocked.Increment(ref _unsent) > MostWaiting) { Cut(); return; }
        _out.Writer.TryWrite(message);
    }

    private async Task Read()
    {
        var head = new byte[4];
        try
        {
            while (await Fill(head))
            {
                int n = BinaryPrimitives.ReadInt32LittleEndian(head);
                if (n is < 1 or > Wire.MostBytes || Came.Count > MostWaiting) break;
                var body = new byte[n];
                if (!await Fill(body)) break;
                Came.Enqueue(body);
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or OperationCanceledException) { }
        Cut();

        async Task<bool> Fill(byte[] all)
        {
            for (int have = 0; have < all.Length;)
            {
                int n = await _socket.ReceiveAsync(all.AsMemory(have), SocketFlags.None);
                if (n == 0) return false;
                have += n;
            }
            return true;
        }
    }

    private async Task Write()
    {
        try
        {
            await foreach (byte[] message in _out.Reader.ReadAllAsync())
            {
                var all = new byte[message.Length + 4];
                BinaryPrimitives.WriteInt32LittleEndian(all, message.Length);
                message.CopyTo(all, 4);
                for (int sent = 0; sent < all.Length;) sent += await _socket.SendAsync(all.AsMemory(sent), SocketFlags.None);
                Interlocked.Decrement(ref _unsent);
            }
            _socket.Shutdown(SocketShutdown.Send);
            await Task.Delay(500);   // the other side closes when it has read everything
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or OperationCanceledException) { }
        Cut();
    }

    public override void Close() { Shut = true; _out.Writer.TryComplete(); }

    /// <summary>Before the program ends: gives the last words a moment to get out.</summary>
    public void Flush(int milliseconds) { try { _writing.Wait(milliseconds); } catch (AggregateException) { } }

    /// <summary>At once, whatever is still on the way.</summary>
    public void Cut()
    {
        Shut = true;
        _out.Writer.TryComplete();
        _socket.Dispose();
    }
}
