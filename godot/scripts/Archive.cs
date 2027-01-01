using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>Saved games and replays on disk. Writing happens in the background, one file after the other.</summary>
public static class Archive
{
    /// <summary>The newest automatic saves are kept, and as many replays.</summary>
    public const int AutoSlots = 3, ReplaysKept = 50;
    /// <summary>The self-test uses a place of its own.</summary>
    public static string Root = "user://";
    /// <summary>Off for screenshots and measurements.</summary>
    public static bool Enabled = true;
    /// <summary>Why the last file could not be written, for the player. Empty when all is well.</summary>
    public static string Problem = "";

    public sealed record Entry(string Path, MatchInfo Info) { public bool Fits => Info.Rules == Rules || Info.Kind == "replay" && Array.IndexOf(Same, Info.Rules) >= 0 && Array.IndexOf(Info.Start.Levels, (int)AiLevel.Easy) < 0; }
    /// <summary>Versions whose replays run exactly the same way with the rules of this one, unless an Easy computer plays in them: 0.9.0 and 0.9.1, then 0.9.2 and 0.9.3.
    /// Saved games hold what the computer remembers, which is not the same any more. Empty this list as soon as anything else in the rules changes.</summary>
    private static readonly string[] Same = ["8ACE94DBFE855540", "2BC6D350593BD031"];

    private static string? _rules;
    public static string Rules => _rules ??= MatchFile.Rules(Godot.FileAccess.GetFileAsString("res://data/game.json"));
    private static Task _writing = Task.CompletedTask;

    public static string Folder(bool replays) => Directory.CreateDirectory(Path.Combine(ProjectSettings.GlobalizePath(Root), replays ? "replays" : "saves")).FullName;

    /// <summary>Newest first. What cannot be read is left out.</summary>
    public static List<Entry> List(bool replays)
    {
        Flush();
        var all = new List<Entry>();
        foreach (string path in Directory.GetFiles(Folder(replays), replays ? "*.replay" : "*.save")) if (Info(path) is { } info) all.Add(new Entry(path, info));
        return [.. all.OrderByDescending(e => e.Info.Written)];
    }

    private static MatchInfo? Info(string path)
    {
        try { using FileStream f = File.OpenRead(path); return MatchFile.ReadInfo(f) is var info && Sane(info) ? info : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
    }

    /// <summary>A damaged file can still look like one: then it says things that cannot be.</summary>
    private static bool Sane(MatchInfo i) => i is { Kind: not null, Name: not null, Rules: not null, Setup: not null, Picture: not null, Start: { Factions: { Length: >= 2 and <= 8 } f } s }
        && Enum.IsDefined(s.Map) && f.All(x => x is >= 0 and < 3) && s.Levels?.Length == f.Length && (s.Teams == null || s.Teams.Length == f.Length) && i.Human >= 0 && i.Human < f.Length && i.Winner < f.Length && i.Written >= 0 && i.Written <= DateTime.MaxValue.Ticks;

    public static MatchFile Read(string path) { Flush(); using FileStream f = File.OpenRead(path); return MatchFile.Read(f); }

    /// <summary>The kind decides about the place: automatic saves replace the oldest one, a quick save the last one.</summary>
    public static void Write(MatchFile file)
    {
        if (!Enabled) return;
        file = file with { Info = file.Info with { Rules = Rules, Written = DateTime.Now.Ticks } };
        bool replay = file.Info.Kind == "replay";
        string folder = Folder(replay);
        _writing = _writing.ContinueWith(_ =>
        {
            try
            {
                string path = Path.Combine(folder, file.Info.Kind switch
                {
                    "auto" => Oldest(folder),
                    "quick" => "quick.save",
                    _ => Free(folder, $"{new DateTime(file.Info.Written):yyyy-MM-dd HH-mm-ss}", replay ? ".replay" : ".save"),
                });
                // Never leaves half a file in place of a whole one.
                string part = path + ".part";
                using (FileStream f = File.Create(part)) file.Write(f);
                File.Move(part, path, true);
                Problem = "";
                if (replay) Tidy(folder, path, file.Info);
            }
            catch (Exception e) { Problem = $"Could not save: {e.Message}"; Journal.Trouble("while saving", e); }
        }, TaskScheduler.Default);
    }

    /// <summary>Two files may be written in the same second.</summary>
    private static string Free(string folder, string name, string ending)
    {
        string free = name + ending;
        for (int i = 2; File.Exists(Path.Combine(folder, free)); i++) free = $"{name} ({i}){ending}";
        return free;
    }

    private static string Oldest(string folder)
    {
        string[] slots = [.. Enumerable.Range(1, AutoSlots).Select(i => $"auto{i}.save")];
        return slots.FirstOrDefault(s => !File.Exists(Path.Combine(folder, s))) ?? slots.MinBy(s => Info(Path.Combine(folder, s))?.Written ?? 0)!;
    }

    /// <summary>A match that was left and taken up again needs only its longer record. And there are only so many.</summary>
    private static void Tidy(string folder, string newest, MatchInfo now)
    {
        var rest = Directory.GetFiles(folder, "*.replay").Where(p => p != newest).Select(p => (Path: p, Info: Info(p))).Where(r => r.Info != null).OrderByDescending(r => r.Info!.Written).ToList();
        foreach ((string path, MatchInfo? info) in rest.ToArray())
            if (info!.Winner == -1 && info.Start.Seed == now.Start.Seed && info.Ticks <= now.Ticks) { File.Delete(path); rest.Remove((path, info)); }
        foreach ((string path, _) in rest.Skip(ReplaysKept - 1)) File.Delete(path);
    }

    public static void Delete(Entry e) { Flush(); try { File.Delete(e.Path); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Problem = x.Message; } }

    /// <summary>Waits until everything is on disk.</summary>
    public static void Flush() => _writing.Wait();

    // ---- Words for the lists ----

    public static string Clock(int ticks) { int s = ticks / Sim.TicksPerSecond; return s < 3600 ? $"{s / 60}:{s % 60:00}" : $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}"; }

    public static string MapName(MapKind map) => map == MapKind.GrandLive ? "GRAND LIVE" : map.ToString().ToUpperInvariant();

    /// <summary>"ADVENT vs JUSTICE", or how many play and how.</summary>
    public static string Sides(GameData data, MatchStart s) =>
        s.Factions.Length == 2 ? string.Join(" vs ", s.Factions.Select(f => data.Factions[f].Name.ToUpperInvariant()))
        : s.Teams != null ? $"{data.Factions[s.Factions[0]].Name.ToUpperInvariant()}, {s.Factions.Length / 2} vs {s.Factions.Length / 2}" : $"{data.Factions[s.Factions[0]].Name.ToUpperInvariant()}, {s.Factions.Length} PLAYERS";

    public static string Result(GameData data, MatchInfo i)
    {
        if (i.Winner == -2) return "DRAW";
        if (i.Winner == -1) return i.Kind == "replay" ? "NOT FINISHED" : "";
        if (!i.Watched) return i.Winner == i.Human || i.Start.Teams is { } t && t[i.Winner] == t[i.Human] ? "VICTORY" : "DEFEAT";
        if (i.Start.Factions.Length == 2) return $"{data.Factions[i.Start.Factions[i.Winner]].Name.ToUpperInvariant()} WINS";
        return i.Start.Teams is { } teams ? $"TEAM {teams[i.Winner] + 1} WINS" : $"{Ui.SideNames[Main.SidesOf(i.Start)[i.Winner]].ToUpperInvariant()} WINS";
    }
}
