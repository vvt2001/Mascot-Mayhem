using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Game.Sim;

namespace Game.Net;

/// <summary>A game in the network. Fits: it plays by the same rules as this one.</summary>
public sealed record Found(IPEndPoint At, string Name, string Version, bool Fits, MapKind Map, int Taken, int Seats, bool Playing);

/// <summary>The host's answer to "is there a game?". The question is a broadcast, the answer goes to the one who asked, so only the host needs a hole in its firewall.</summary>
internal sealed class Beacon : IDisposable
{
    internal static readonly byte[] Question = [.. Encoding.ASCII.GetBytes("MAYHEM?1"), .. new byte[120]];   // longer than the answer, so that nobody can use it to flood others
    internal static readonly byte[] Mark = Encoding.ASCII.GetBytes("MAYHEM!1");
    private readonly Socket _socket;

    internal Beacon(int port)
    {
        _socket = Udp();
        try { _socket.Bind(new IPEndPoint(IPAddress.Any, port)); }
        catch (SocketException) { _socket.Dispose(); throw; }
    }

    internal static Socket Udp()
    {
        var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
        // Without this Windows reports a closed port at the other end as an error of this socket.
        if (OperatingSystem.IsWindows()) s.IOControl(-1744830452, [0, 0, 0, 0], null);
        return s;
    }

    internal void Answer(string version, string rules, Room room)
    {
        var got = new byte[256];
        for (int i = 0; i < 20; i++)
        {
            try
            {
                if (_socket.Available == 0) return;
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n = _socket.ReceiveFrom(got, ref from);
                if (n != Question.Length || !got.AsSpan(0, n).SequenceEqual(Question)) continue;
                using var to = new MemoryStream();
                using (var w = new BinaryWriter(to, Encoding.UTF8, true))
                {
                    w.Write(Mark); w.Write(rules); w.Write(version); w.Write(room.Name);
                    w.Write((byte)room.Map); w.Write((byte)room.Seats.Count(s => s.Taken)); w.Write((byte)room.Seats.Count(s => s.Kind != SeatKind.Closed)); w.Write(room.Playing);
                }
                if (to.Length <= Question.Length) _socket.SendTo(to.ToArray(), from);
            }
            catch (SocketException) { return; }
        }
    }

    public void Dispose() => _socket.Dispose();
}

/// <summary>Looks for games in the network. Pump is called many times a second.</summary>
public sealed class Finder : IDisposable
{
    private readonly Socket _socket = Beacon.Udp();
    private readonly string _rules;
    private readonly Dictionary<IPEndPoint, (Found Game, long Seen)> _games = [];
    private long _asked = -10_000;
    private Task _asking = Task.CompletedTask;
    private const int Every = 1000, Forget = 3500;

    public Finder(string rules)
    {
        _rules = rules;
        _socket.EnableBroadcast = true;
        _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
    }

    /// <summary>In an order that does not jump about.</summary>
    public Found[] Games => [.. _games.Values.Select(g => g.Game).OrderBy(g => g.Playing).ThenBy(g => g.Name, StringComparer.Ordinal).ThenBy(g => g.At.ToString(), StringComparer.Ordinal)];

    public void Pump()
    {
        long now = Environment.TickCount64;
        if (now - _asked >= Every && _asking.IsCompleted)
        {
            _asked = now;
            _asking = Task.Run(Ask);   // to list the network cards takes a moment
        }
        var got = new byte[512];
        for (int i = 0; i < 50; i++)
        {
            try
            {
                if (_socket.Available == 0) break;
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n = _socket.ReceiveFrom(got, ref from);
                if (Read(got.AsSpan(0, n).ToArray(), (IPEndPoint)from) is { } found) _games[found.At] = (found, now);
            }
            catch (SocketException) { break; }
        }
        foreach (IPEndPoint gone in _games.Where(g => now - g.Value.Seen > Forget).Select(g => g.Key).ToArray()) _games.Remove(gone);
        // A game on this computer answers on more than one of its addresses.
        foreach (var twice in _games.Values.GroupBy(g => (g.Game.Name, g.Game.At.Port, IsOwn(g.Game.At.Address))).Where(g => g.Key.Item3 && g.Count() > 1))
            foreach ((Found game, _) in twice.OrderBy(g => IPAddress.IsLoopback(g.Game.At.Address) ? 0 : 1).Skip(1).ToArray()) _games.Remove(game.At);
    }

    private volatile string[] _own = [];
    private bool IsOwn(IPAddress a) => IPAddress.IsLoopback(a) || Array.IndexOf(_own, a.ToString()) >= 0;

    private Found? Read(byte[] m, IPEndPoint from)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(m), Encoding.UTF8);
            if (!r.ReadBytes(Beacon.Mark.Length).AsSpan().SequenceEqual(Beacon.Mark)) return null;
            string rules = r.ReadString(), version = Wire.Clean(r.ReadString(), 12), name = Wire.Clean(r.ReadString(), Wire.NameLength + 10);
            var map = (MapKind)r.ReadByte();
            return new Found(from, name, version, rules == _rules, Enum.IsDefined(map) ? map : MapKind.Duet, r.ReadByte(), r.ReadByte(), r.ReadBoolean());
        }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException) { return null; }
    }

    private void Ask()
    {
        var to = new List<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
        var own = new List<string>();
        try
        {
            // The general broadcast leaves by one card only, which may well be the wrong one.
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                foreach (UnicastIPAddressInformation a in n.GetIPProperties().UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                    own.Add(a.Address.ToString());
                    byte[] ip = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                    if (mask[3] < 255) to.Add(new IPAddress((byte[])[(byte)(ip[0] | ~mask[0]), (byte)(ip[1] | ~mask[1]), (byte)(ip[2] | ~mask[2]), (byte)(ip[3] | ~mask[3])]));
                }
            }
        }
        catch (NetworkInformationException) { }
        _own = [.. own];
        foreach (IPAddress a in to.Distinct())
            for (int p = LanHost.FirstPort; p < LanHost.FirstPort + LanHost.Ports; p++)
                try { _socket.SendTo(Beacon.Question, new IPEndPoint(a, p)); }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    }

    public void Dispose() => _socket.Dispose();
}
