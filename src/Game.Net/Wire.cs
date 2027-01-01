using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Game.Sim;

namespace Game.Net;

/// <summary>What the first byte of a message says. The upper half is sent by a player to the host, the lower half by the host to a player.</summary>
public enum Msg : byte
{
    Hello, Choose, Orders, Done, Say, Pause, Pong, Bye,
    Refused, Welcome, Room, Start, Turn, Said, Hold, Apart, Ping,
}

/// <summary>Why the match stands still. Who: a name. Seconds: how long the host still waits.</summary>
public enum HoldKind : byte { None, Loading, Waiting, Paused, Host }
public sealed record Hold(HoldKind Kind, string Who = "", int Seconds = 0) { public static readonly Hold None = new(HoldKind.None); }

/// <summary>The orders of one tick, the same for everybody.</summary>
public sealed record Turn(int Tick, List<Command> Orders);

/// <summary>How messages look on the way. Whatever comes in may be damaged or made up, so reading either gives something that makes sense or throws an InvalidDataException.</summary>
public static class Wire
{
    /// <summary>Goes up when messages change. Players with another number cannot join.</summary>
    public const int Protocol = 2;
    public const int MostBytes = 256 * 1024, MostUnits = 400, MostOrders = 40, NameLength = 14, TextLength = 90;
    /// <summary>What a player is called who has not entered a name.</summary>
    public const string NoName = "Player";

    public static byte[] Pack(Msg type, Action<BinaryWriter>? body = null)
    {
        using var to = new MemoryStream();
        using (var w = new BinaryWriter(to, Encoding.UTF8, true)) { w.Write((byte)type); body?.Invoke(w); }
        return to.ToArray();
    }

    /// <summary>Hands the message to read. False if it made no sense.</summary>
    public static bool Open(byte[] message, Action<Msg, BinaryReader> read)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(message), Encoding.UTF8);
            read((Msg)r.ReadByte(), r);
            return true;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or FormatException or ArgumentException or JsonException or NotSupportedException or InvalidOperationException or OverflowException) { return false; }
    }

    public static void Json<T>(BinaryWriter w, T value) => w.Write(JsonSerializer.Serialize(value));
    public static T Json<T>(BinaryReader r) => JsonSerializer.Deserialize<T>(r.ReadString()) ?? throw new InvalidDataException("Nothing in it");

    /// <summary>The pixel font has only the letters of a keyboard: accents are taken off, everything else is left out.</summary>
    public static string Clean(string text, int most)
    {
        var s = new StringBuilder();
        foreach (char c in text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            if (c is >= ' ' and <= '~') s.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Control or UnicodeCategory.Surrogate) && s.Length > 0 && s[^1] != '?') s.Append('?');
        return s.Length > most ? s.ToString(0, most) : s.ToString();
    }

    public static void Write(BinaryWriter w, IReadOnlyList<Command> orders)
    {
        w.Write7BitEncodedInt(orders.Count);
        foreach (Command c in orders)
        {
            w.Write((byte)c.Player); w.Write((byte)c.Type); w.Write((byte)((c.Queued ? 1 : 0) | (c.Off ? 2 : 0)));
            w.Write(c.Pos.X.Raw); w.Write(c.Pos.Y.Raw);
            if (c.Type == CommandType.Patrol) { w.Write(c.To.X.Raw); w.Write(c.To.Y.Raw); }
            foreach (int v in (int[])[c.Target, c.Def, c.CellX, c.CellY, c.Units.Length, .. c.Units]) w.Write7BitEncodedInt(v);
        }
    }

    /// <summary>most: how many there may be. A place far outside of the map or a kind of thing that does not exist is left to the rules, which know what to do with it.</summary>
    public static List<Command> Orders(BinaryReader r, int most)
    {
        int n = r.Read7BitEncodedInt();
        if (n < 0 || n > most) throw new InvalidDataException("Too many orders");
        var all = new List<Command>(n);
        for (int i = 0; i < n; i++)
        {
            var c = new Command { Player = r.ReadByte(), Type = (CommandType)r.ReadByte() };
            if (c.Type > CommandType.Leave) throw new InvalidDataException("No such order");
            byte flags = r.ReadByte();
            c.Queued = (flags & 1) != 0; c.Off = (flags & 2) != 0;
            c.Pos = new FixVec2(Near(r.ReadInt64()), Near(r.ReadInt64()));
            if (c.Type == CommandType.Patrol) c.To = new FixVec2(Near(r.ReadInt64()), Near(r.ReadInt64()));
            c.Target = r.Read7BitEncodedInt(); c.Def = Math.Clamp(r.Read7BitEncodedInt(), -1, 10_000);
            c.CellX = Math.Clamp(r.Read7BitEncodedInt(), -1000, 1000); c.CellY = Math.Clamp(r.Read7BitEncodedInt(), -1000, 1000);
            int units = r.Read7BitEncodedInt();
            if (units is < 0 or > MostUnits) throw new InvalidDataException("Too many units");
            c.Units = new int[units];
            for (int k = 0; k < units; k++) c.Units[k] = r.Read7BitEncodedInt();
            all.Add(c);
        }
        return all;

        static Fix Near(long raw) => Fix.FromRaw(Math.Clamp(raw, -Edge, Edge));
    }

    private const long Edge = 1000L << Fix.Shift;
}
