using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>
/// What happened in this run of the game: a text file of its own in the folder logs, written line by line, so that it is still there after a crash.
/// Errors of the engine and of the scripts end up in it too, and on Windows also the last words of .NET when nothing can be saved any more.
/// It says nothing about the person who plays, so it can be sent to somebody.
/// </summary>
public static class Journal
{
    private const int Kept = 10, Largest = 4_000_000;
    private const string Goodbye = "Closed normally";
    /// <summary>Seconds without a sign of life before that is worth a line.</summary>
    private const int Still = 10;

    private static readonly object Gate = new();
    private static StreamWriter? _to;
    private static Ear? _ear;
    private static System.Threading.Timer? _watch;
    private static Exception? _last;
    private static readonly Dictionary<string, int> Seen = [];
    private static long _alive;
    private static bool _still;
    /// <summary>The folder of the person who plays. It often has their name, and errors about files say where they are.</summary>
    private static readonly string Home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);

    /// <summary>The file of this run, or empty when none is written.</summary>
    public static string File { get; private set; } = "";
    /// <summary>The file of the run before this one, if that did not end the way it should. Empty once the player knows.</summary>
    public static string Crashed = "";
    /// <summary>What the game is doing right now, in case it never gets to an end with it.</summary>
    public static volatile string Doing = "starting";

    public static string Folder => Directory.CreateDirectory(Path.Combine(ProjectSettings.GlobalizePath(Archive.Root), "logs")).FullName;

    public static void Open()
    {
        try
        {
            string[] old = [.. Directory.GetFiles(Folder, "game *.log").Order(StringComparer.Ordinal)];
            Crashed = old.Length > 0 && Broken(old[^1]) ? old[^1] : "";
            foreach (string f in old.SkipLast(Kept - 1)) System.IO.File.Delete(f);
            string name = $"game {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
            File = Path.Combine(Folder, name + ".log");
            for (int i = 2; System.IO.File.Exists(File); i++) File = Path.Combine(Folder, $"{name} ({i}).log");
            _to = new StreamWriter(new FileStream(File, FileMode.Append, System.IO.FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { File = ""; return; }   // the game goes on without it
        Write($"{ProjectSettings.GetSetting("application/config/name")} {ProjectSettings.GetSetting("application/config/version")}, rules {Archive.Rules}, {(OS.HasFeature("template") ? "exported" : "from the editor")}{(OS.IsDebugBuild() ? ", debug" : "")}");
        Write($"{OS.GetName()} {OS.GetVersion()}, {OS.GetProcessorName().Trim()} x{OS.GetProcessorCount()}, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 20} MB of memory, .NET {System.Environment.Version}");
        Write($"{(DisplayServer.GetName() == "headless" ? "no window" : $"{RenderingServer.GetVideoAdapterName()}, driver {string.Join(" ", OS.GetVideoAdapterDriverInfo())}, {RenderingServer.GetCurrentRenderingMethod()} {RenderingServer.GetVideoAdapterApiVersion()}, screen {DisplayServer.ScreenGetSize()}, window {DisplayServer.WindowGetSize()}")}");
        if (Crashed != "") Write($"The run before this one did not end normally: {Path.GetFileName(Crashed)}");
        OS.AddLogger(_ear = new Ear());
        AppDomain.CurrentDomain.FirstChanceException += Remember;
        AppDomain.CurrentDomain.UnhandledException += Unhandled;
        TaskScheduler.UnobservedTaskException += Unobserved;
        if (OperatingSystem.IsWindows() && OS.HasFeature("template")) KeepLastWords(File);
        Alive();
        _watch = new System.Threading.Timer(_ => Look(), null, 2000, 2000);
    }

    /// <summary>The game ends because somebody wanted it to.</summary>
    public static void Close()
    {
        if (_to == null) return;
        _watch?.Dispose();
        AppDomain.CurrentDomain.FirstChanceException -= Remember;
        AppDomain.CurrentDomain.UnhandledException -= Unhandled;
        TaskScheduler.UnobservedTaskException -= Unobserved;
        OS.RemoveLogger(_ear);
        Write(Goodbye);
        lock (Gate) { _to.Dispose(); _to = null; }
    }

    /// <summary>A run without its goodbye, unless it is still going on. The engine may have added some words after that.</summary>
    public static bool Broken(string file)
    {
        try
        {
            using var f = new FileStream(file, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read);   // fails while another game writes to it
            f.Seek(-Math.Min(20000, f.Length), SeekOrigin.End);
            using var r = new StreamReader(f);
            return !r.ReadToEnd().Contains("  " + Goodbye);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Opens the folder with this file, or the one of the run that ended badly.</summary>
    public static void Show()
    {
        string file = Crashed != "" ? Crashed : File;
        if (file != "") OS.ShellShowInFileManager(file); else OS.ShellOpen(Folder);
    }

    public static void Write(string text)
    {
        if (Home.Length > 3) text = text.Replace(Home, "(home)", StringComparison.OrdinalIgnoreCase).Replace(Home.Replace('\\', '/'), "(home)", StringComparison.OrdinalIgnoreCase);
        lock (Gate)
        {
            if (_to == null || _to.BaseStream.Length > Largest) return;
            try
            {
                _to.BaseStream.Seek(0, SeekOrigin.End);   // .NET and the engine write to the same file behind our back
                _to.WriteLine($"{DateTime.Now:HH:mm:ss}  {text.TrimEnd().Replace("\r", "").Replace("\n", "\n          ")}");
            }
            catch (IOException) { }   // a full disk is no reason to stop the game
        }
    }

    // ---- Matches ----

    private static double _worst, _sum;
    private static int _ticks;

    /// <summary>how: "Match", "Loaded", "Replay" or the like.</summary>
    public static void Begin(string how, GameData data, MatchStart s, int tick, bool watched)
    {
        (_worst, _sum, _ticks) = (0, 0, 0);
        string Who(int p) => $"{data.Factions[s.Factions[p]].Id}{(s.Levels[p] >= 0 ? $" ({(AiLevel)s.Levels[p]})" : "")}{(s.Teams != null ? $" team {s.Teams[p] + 1}" : "")}";
        Write($"{how}: {s.Map}, {string.Join(", ", s.Factions.Select((_, p) => Who(p)))}, seed {s.Seed}{(s.Pets ? ", with pets" : "")}{(tick > 0 ? $", from {Archive.Clock(tick)}" : "")}{(watched ? ", watched" : "")}");
    }

    /// <summary>After every tick of a match. Once a minute that makes a line.</summary>
    public static void Tick(Sim sim, double ms)
    {
        _sum += ms; _ticks++;
        _worst = Math.Max(_worst, ms);
        if (sim.Tick % (60 * Sim.TicksPerSecond) != 0) return;
        var units = new int[sim.Players.Length];
        var buildings = new int[sim.Players.Length];
        foreach (Entity e in sim.Entities) if (e.Alive && e.Owner >= 0) (e.IsBuilding ? buildings : units)[e.Owner]++;
        Write($"  {Archive.Clock(sim.Tick)}  {Engine.GetFramesPerSecond():0} pictures a second, rules {_sum / _ticks:0.0} ms (at most {_worst:0}), {System.Environment.WorkingSet >> 20} MB; units/buildings {string.Join(" ", sim.Players.Select(p => p.Defeated ? "out" : $"{units[p.Id]}/{buildings[p.Id]}"))}");
        (_worst, _sum, _ticks) = (0, 0, 0);
    }

    // ---- Trouble ----

    public static void Trouble(string what, Exception e) => Write($"ERROR {what}: {e}");

    /// <summary>The main loop is still running.</summary>
    public static void Alive() => Interlocked.Exchange(ref _alive, System.Environment.TickCount64);

    private static void Look()
    {
        // The engine repeats itself with every picture if something is wrong there.
        if (_lastWords && new FileInfo(File).Length > 2 * Largest) { _lastWords = false; _wfreopen("NUL", "a", __acrt_iob_func(2)); }
        long since = (System.Environment.TickCount64 - Interlocked.Read(ref _alive)) / 1000;
        if (!_still && since >= Still) { _still = true; Write($"The game has not moved for {since} seconds. It was busy with: {Doing}"); }
        else if (_still && since < Still) { _still = false; Write("It moves again"); }
    }

    private static void Remember(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) => _last = e.Exception;
    private static void Unhandled(object sender, UnhandledExceptionEventArgs e) => Write($"CRASH while busy with {Doing}: {e.ExceptionObject}");
    private static void Unobserved(object? sender, UnobservedTaskExceptionEventArgs e) => Write($"ERROR in the background: {e.Exception}");

    /// <summary>The same error can come up with every picture, so it is written the first three times and then ever more seldom.</summary>
    internal static void Report(string kind, string what, string where)
    {
        lock (Gate)
        {
            string key = kind + what + where;
            int n = Seen[key] = Seen.GetValueOrDefault(key) + 1;
            if (n > 3 && n is not (10 or 100 or 1000 or 10000 or 100000)) return;
            // An error in a script comes without the way it took, but the exception behind it knows.
            string way = n == 1 && _last is { } e && e.Message != "" && what.Contains(e.Message) ? "\n" + e : "";
            Write($"{kind} {what} [{where}]{(n > 3 ? $" (for the {n}th time)" : "")}{way}");
        }
    }

    // ---- Windows ----

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int which, IntPtr handle);
    [DllImport("ucrtbase.dll")]
    private static extern IntPtr __acrt_iob_func(uint which);
    [DllImport("ucrtbase.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr _wfreopen(string name, string mode, IntPtr stream);
    [DllImport("ucrtbase.dll")]
    private static extern int setvbuf(IntPtr stream, IntPtr buffer, int mode, nuint size);

    /// <summary>When the program is beyond help, for example after a stack overflow, .NET writes the reason to the error output. A game with a window has none,
    /// so this gives it one: the end of the file. Some of it goes through Windows and some through the C library, which has looked for the output long ago.</summary>
    private static bool _lastWords;
    private static void KeepLastWords(string file)
    {
        const uint append = 0x4, attributes = 0x80, synchronize = 0x100000, everybody = 7, openAlways = 4;
        const int unbuffered = 4;
        IntPtr h = CreateFileW(file, append | attributes | synchronize, everybody, IntPtr.Zero, openAlways, attributes, IntPtr.Zero);
        if (h != new IntPtr(-1)) SetStdHandle(-12, h);
        try { if (_wfreopen(file, "a", __acrt_iob_func(2)) is var s && s != IntPtr.Zero) { setvbuf(s, IntPtr.Zero, unbuffered, 0); _lastWords = true; } }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }
}

/// <summary>Hears every error and warning of the engine and the scripts.</summary>
public sealed partial class Ear : Logger
{
    public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces) =>
        Journal.Report(errorType == (int)ErrorType.Warning ? "WARNING" : "ERROR", rationale != "" && code != "" && rationale != code ? $"{rationale} ({code})" : rationale != "" ? rationale : code, $"{function}, {file}:{line}");
}
