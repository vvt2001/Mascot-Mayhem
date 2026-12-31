using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Game.Sim;

/// <summary>What a list of saves and replays shows, without reading the rest of the file.</summary>
public sealed record MatchInfo
{
    /// <summary>"replay", "auto", "quick" or "save".</summary>
    public string Kind { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>When it was written, in ticks of the clock at that place.</summary>
    public long Written { get; init; }
    public string Rules { get; init; } = "";
    public MatchStart Start { get; init; } = null!;
    /// <summary>The player who gave the orders; nobody did when Watched.</summary>
    public int Human { get; init; }
    public bool Watched { get; init; }
    /// <summary>Length in ticks, and how it ended: see Sim.Winner.</summary>
    public int Ticks { get; init; }
    public int Winner { get; init; } = -1;
    /// <summary>Of the last state, to find out whether a replay still goes the same way.</summary>
    public ulong Hash { get; init; }
    /// <summary>The choices in the menu, for playing the same again.</summary>
    public string Setup { get; init; } = "";
    /// <summary>The minimap as a PNG.</summary>
    public byte[] Picture { get; init; } = [];
}

/// <summary>A match on disk: the info, then packed the orders and, for a save, the state and what the player remembers.</summary>
public sealed record MatchFile(MatchInfo Info, CommandLog Log, byte[] State, byte[] View)
{
    private static readonly byte[] Mark = Encoding.ASCII.GetBytes("MAYHEM1\n");

    /// <summary>Two builds with the same number play by exactly the same rules and keep the same things in their snapshots.</summary>
    public static string Rules(string gameJson)
    {
        string code = "";
        foreach (AssemblyMetadataAttribute a in typeof(MatchFile).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()) if (a.Key == "Rules") code = a.Value ?? "";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(code + gameJson.Replace("\r", "")))).Substring(0, 16);
    }

    public static byte[] Pack(byte[] raw)
    {
        using var to = new MemoryStream();
        using (var z = new DeflateStream(to, CompressionLevel.Fastest)) z.Write(raw);
        return to.ToArray();
    }

    public static byte[] Unpack(byte[] packed)
    {
        using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var to = new MemoryStream();
        z.CopyTo(to);
        return to.ToArray();
    }

    public void Write(Stream to)
    {
        using var w = new BinaryWriter(to, Encoding.UTF8, true);
        w.Write(Mark);
        byte[] info = JsonSerializer.SerializeToUtf8Bytes(Info);
        w.Write(info.Length); w.Write(info);
        using var body = new MemoryStream();
        using (var b = new BinaryWriter(body, Encoding.UTF8, true)) { Log.Write(b); b.Write(State.Length); b.Write(State); b.Write(View.Length); b.Write(View); }
        byte[] packed = Pack(body.ToArray());
        w.Write(packed.Length); w.Write(packed);
    }

    /// <summary>Throws an exception that is made for the player's eyes if this is no match file.</summary>
    public static MatchInfo ReadInfo(Stream from)
    {
        using var r = new BinaryReader(from, Encoding.UTF8, true);
        return ReadInfo(r);
    }

    private static MatchInfo ReadInfo(BinaryReader r)
    {
        try
        {
            if (!r.ReadBytes(Mark.Length).AsSpan().SequenceEqual(Mark)) throw new InvalidDataException("This is not a file of this game");
            int n = r.ReadInt32();
            if (n is < 2 or > 4_000_000) throw new InvalidDataException("The file is damaged");
            return JsonSerializer.Deserialize<MatchInfo>(r.ReadBytes(n)) is { Start: not null } info ? info : throw new InvalidDataException("The file is damaged");
        }
        catch (Exception e) when (e is EndOfStreamException or JsonException) { throw new InvalidDataException("The file is damaged", e); }
    }

    public static MatchFile Read(Stream from)
    {
        using var r = new BinaryReader(from, Encoding.UTF8, true);
        MatchInfo info = ReadInfo(r);
        try
        {
            int n = r.ReadInt32();
            byte[] packed = r.ReadBytes(Math.Max(0, n));
            if (packed.Length != n) throw new EndOfStreamException();   // cut off
            using var b = new BinaryReader(new MemoryStream(Unpack(packed)));
            CommandLog log = CommandLog.Read(b);
            byte[] state = b.ReadBytes(b.ReadInt32()), view = b.ReadBytes(b.ReadInt32());
            return new MatchFile(info, log, state, view);
        }
        catch (Exception e) when (e is EndOfStreamException or InvalidDataException or ArgumentException or FormatException) { throw new InvalidDataException("The file is damaged", e); }
    }
}
