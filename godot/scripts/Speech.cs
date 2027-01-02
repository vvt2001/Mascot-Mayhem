using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>The language of the game. All texts in the code are English; data/vi.json has the Vietnamese ones, with the English text as the key and {0}, {1} for the parts that change.
/// Names are in that file too; only those of the mascots, the creatures and the resources are the same in both languages. Labels and buttons translate themselves when they are shown and keep the English text in Text;
/// whoever draws or measures a text by hand asks In() first.</summary>
public partial class Speech : Translation
{
    public static bool Vietnamese { get; private set; }
    /// <summary>The command line decides, whatever the settings say.</summary>
    public static bool? Forced;
    /// <summary>Texts without a translation go into this file, for the tests.</summary>
    public static string Report = "";
    public static readonly HashSet<string> Unknown = [];

    private static Speech? _vietnamese;
    private static readonly Dictionary<string, string> Exact = [], Loud = [], Known = [];
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The English names of units, buildings, and of upgrades and abilities.</summary>
    public static string[] Units { get; private set; } = [];
    public static string[] Buildings { get; private set; } = [];
    public static string[] Skills { get; private set; } = [];
    private static Template[] _templates = [];

    /// <summary>"{0} arrives in {1} s". Letters: how much of it is fixed, the most first. Numbers: too little is fixed to fit in anything but a number.</summary>
    private sealed record Template(string From, string To, string Start, string End, int Letters)
    {
        private readonly Lazy<Regex> _exact = new(() => Pattern(From, Letters, RegexOptions.None)), _loud = new(() => Pattern(From, Letters, RegexOptions.IgnoreCase));

        private static Regex Pattern(string from, int letters, RegexOptions more) =>
            new("^" + Regex.Replace(Regex.Escape(from), @"\\\{\d\}", letters < 3 || Regex.IsMatch(from, @"^\{0\} [a-z]") && letters < 6 ? @"(-?[\d.,:]+)" : "(.+?)").Replace(@"\.(.+?)", @"\.(.*?)") + "$", more | RegexOptions.CultureInvariant | (from.Contains('\n') ? RegexOptions.Singleline : RegexOptions.None));

        public string? Fill(string text, bool loud)
        {
            StringComparison how = loud ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!text.StartsWith(Start, how) || !text.EndsWith(End, how)) return null;
            return (loud ? _loud : _exact).Value.Match(text) is { Success: true } m ? Regex.Replace(To, @"\{(\d)\}", hole => Part(m.Groups[hole.Groups[1].Value[0] - '0' + 1].Value)) : null;
        }
    }

    public override StringName _GetMessage(StringName srcMessage, StringName context) => In(srcMessage.ToString());

    /// <summary>Changes the language at once, for everything that is on the screen as well.</summary>
    public static void Use(bool vietnamese)
    {
        if (_vietnamese == null)
        {
            Read();
            TranslationServer.AddTranslation(_vietnamese = new Speech { Locale = "vi" });
        }
        Vietnamese = vietnamese;
        Ui.Dress();
        TranslationServer.SetLocale(vietnamese ? "vi" : "en");
    }

    private static void Read()
    {
        foreach ((string from, string to) in JsonSerializer.Deserialize<Dictionary<string, string>>(Godot.FileAccess.GetFileAsString("res://data/vi.json"))!) { Exact[from] = to; Loud[from.ToUpperInvariant()] = to.ToUpperInvariant(); }
        _templates = [.. Exact.Where(t => t.Key.Contains("{0}")).Select(t => new Template(t.Key, t.Value, t.Key[..t.Key.IndexOf('{')], t.Key[(t.Key.LastIndexOf('}') + 1)..], Regex.Replace(t.Key, @"\{\d\}", "").Count(char.IsLetter)))
            .OrderByDescending(t => t.Letters)];
        GameData data = GameData.Parse(Godot.FileAccess.GetFileAsString("res://data/game.json"));
        foreach (string name in (string[])[.. data.Entities.Select(d => d.Name), .. data.Upgrades.Select(u => u.Name), .. data.Abilities.Select(a => a.Name), .. data.Factions.Select(f => f.Name), .. data.Pets.Kinds.SelectMany(p => p.Skills.Select(s => s.Name).Append(p.Name).Append(p.Gift))]) Names.Add(name);
        Units = [.. data.Entities.Where(d => d.Faction >= 0 && d.Kind != EntityKind.Building).Select(d => d.Name).Distinct()];
        Buildings = [.. data.Entities.Where(d => d.Faction >= 0 && d.Kind == EntityKind.Building).Select(d => d.Name)];
        Skills = [.. data.Upgrades.Select(u => u.Name).Concat(data.Abilities.Select(a => a.Name)).Except(Units).Distinct()];
    }

    /// <summary>The text in the language of the player.</summary>
    public static string In(string text)
    {
        if (!Vietnamese || text == "") return text;
        if (Known.TryGetValue(text, out string? known)) return known;
        if (Known.Count > 20000) Known.Clear();   // clocks and counters make new ones all the time
        string said = Coloured(text);
        Known[text] = said;
        Known.TryAdd(said, said);
        return said;
    }

    /// <summary>Colours are * in the file: "Select *a worker*".</summary>
    private static string Coloured(string text)
    {
        if (!text.Contains("[color=")) return Say(text);
        var colours = new Queue<string>();
        string said = Say(Regex.Replace(text, @"\[color=[^\]]*\](.*?)\[/color\]", m => { colours.Enqueue(m.Value[..(m.Value.IndexOf(']') + 1)]); return $"*{m.Groups[1].Value}*"; }, RegexOptions.Singleline));
        return Regex.Replace(said, @"\*(.*?)\*", m => (colours.TryDequeue(out string? c) ? c : "") + m.Groups[1].Value + "[/color]", RegexOptions.Singleline);
    }

    private static string Say(string text)
    {
        if (Find(text) is { } said) return said;
        if (Names.Contains(text) || !Regex.IsMatch(text, "[A-Za-z]{2}") || Regex.IsMatch(text, "[À-ỹ]")) return text;
        Miss(text);
        return text;
    }

    /// <summary>null: there is nothing for it in the file, and nothing for any part of it.</summary>
    private static string? Find(string text)
    {
        if (Exact.TryGetValue(text, out string? said)) return said;
        if (Names.Contains(text)) return Called(text) is var name && name != text ? name : null;
        // "3 Ruffian", "Pebble x2" and "Thick Skin 2"
        if (Regex.Match(text, @"^(\d+ )?(.+?)( x?\d+)?$") is { Success: true } m && m.Groups[2].Length < text.Length && Names.Contains(m.Groups[2].Value)) return m.Groups[1].Value + Called(m.Groups[2].Value) + m.Groups[3].Value;
        bool loud = text.Any(char.IsLetter) && text == text.ToUpperInvariant();
        if (loud && Loud.TryGetValue(text, out said)) return said;
        foreach (Template t in _templates) if (t.Fill(text, false) is { } filled) return filled;
        if (loud) foreach (Template t in _templates) if (t.Fill(text, true) is { } filled) return filled.ToUpperInvariant();
        return Pieces(text, "\n") ?? Pieces(text, "  ") ?? Pieces(text, ": ", 2);
    }

    /// <summary>What something with this name is called in Vietnamese.</summary>
    private static string Called(string name) => Exact.TryGetValue(name, out string? said) ? said : Loud.TryGetValue(name.ToUpperInvariant(), out said) ? said : name;

    private static string? Pieces(string text, string between, int most = int.MaxValue)
    {
        if (!text.Contains(between)) return null;
        bool any = false;
        string[] parts = text.Split(between, most);
        for (int i = 0; i < parts.Length; i++) if (Find(parts[i]) is { } said) { any = true; parts[i] = said; } else if (between == "\n" && any) parts[i] = Say(parts[i]);
        return any ? string.Join(between, parts) : null;
    }

    /// <summary>What stands in the place of a {0}: "a Ruffian" and "Ruffians" are "Ruffian", a list of names is one name after the other, and everything else is a text like any other.</summary>
    private static string Part(string text)
    {
        string name = Regex.Replace(text, "^(?:an?|the) ", "");
        if (Exact.TryGetValue(text, out string? whole)) return whole;
        if (Names.Contains(name)) return Called(name);
        foreach (string one in (string[])[name.Replace("men", "man"), name.TrimEnd('s'), name.EndsWith("ies") ? name[..^3] + "y" : name]) if (Names.Contains(one)) return Called(one);
        if (text.Split(", ") is { Length: > 1 } list && list.All(Names.Contains)) return string.Join(", ", list.Select(Called));
        return Find(text) ?? text;
    }

    private static void Miss(string text)
    {
        if (!Unknown.Add(text) || Report == "") return;
        File.AppendAllText(Report, text.Replace("\n", "\\n") + "\n");
    }
}
