using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>A word that means nothing to somebody new. Icon is a picture in res://art or "". In About, {hq}, {supply}, {refinery} and {crystal} stand for names of buildings.
/// Pattern finds the word in other texts; if it has a group, only that part is meant.</summary>
public sealed record Word(string Name, string Icon, string About, string Pattern);

/// <summary>The words of the game and what they mean, for the boxes next to the texts they are used in and for the list under HOW TO PLAY.</summary>
public static class Words
{
    /// <summary>The colour of a word that can be explained.</summary>
    public static readonly Color Lit = new("8fe8ff");

    public static readonly Word[] All =
    [
        new("Penlight", "hud/res_penlight", "Pays for nearly everything. Workers harvest it and carry it to {hq}.", @"\bPenlights?\b"),
        new("Kirameki", "hud/res_kirameki", "Pays for stronger units and upgrades. Build {refinery} on a Kirameki Spring and send 3 workers.", @"\bKirameki\b(?! (?:Pump|Well))"),
        new("Supply", "hud/res_supply", "Used by units. The counter shows used and total. {supply} adds 8, up to 200 (1000 on Encore).", @"\b[Ss]upply\b"),
        new("Energy", "ui/badge_energy", "Used up by special abilities. Recharges over time.", @"\b[Ee]nergy\b(?! Drink)"),
        new("Shield", "hud/halo", "Absorbs damage before health does, and recharges by itself.", @"\b[Ss]hields?\b"),
        new("Armor", "hud/hold", "Every hit does that much less damage.", @"\b[Aa]rmor\b"),
        new("Splash", "hud/attack", "Also damages units around the target.", @"\bSplash\b"),
        new("Hidden", "hud/cloak", "Cannot be seen or attacked unless a Lookout is nearby.", @"\b([Hh]idden|[Ii]nvisible|[Cc]loaked|[Bb]urrowed)\b"),
        new("Lookout", "ui/badge_sight", "Reveals hidden units nearby. Without one you cannot attack them.", @"(?<!Hooman )\bLookouts?\b"),
        new("Rally point", "hud/rally", "New units go there on their own. To set it, select the building and right click a place.", @"\b[Rr]ally point\b"),
        new("Add-on", "hud/land", "Built on the right side of a building. Unlocks more units or upgrades.", @"\b[Aa]dd-ons?\b"),
        new("Hatchling", "hud/larva", "All Advent units hatch from them. {cell} gets a new one every 14 s, up to 3.", @"\b[Hh]atchlings?\b"),
        new("Gloom", "", "Dark ground around Advent buildings. Advent builds on it, other factions cannot.", @"\bGloom\b"),
        new("Power", "", "Most Promise buildings only work near {crystal}.", @"\b(?:[Nn]eeds|No|the|[Gg]ives) (power)\b"),
        new("Mascots and machines", "", "Some abilities affect only mascots, others only machines. Some units are both.", @"\b(?:[Mm]ascot|[Mm]achine)s?\b(?! (?:Annex|Shop))"),
    ];

    private static readonly Regex[] Patterns = [.. All.Select(w => new Regex(w.Pattern, RegexOptions.Compiled))];

    public static Word? Find(string name) => All.FirstOrDefault(w => w.Name == name);

    /// <summary>Where words that can be explained stand in a line, from left to right.</summary>
    public static IEnumerable<(int From, int Length, Word Word)> Spots(string text) => Enumerable.Range(0, All.Length)
        .SelectMany(i => Patterns[i].Matches(text).Select(m => m.Groups[^1] is var g ? (g.Index, g.Length, All[i]) : default)).OrderBy(s => s.Item1);

    /// <summary>Every one of them once, in the order in which they come up.</summary>
    public static IEnumerable<Word> In(string text) => Spots(text).Select(s => s.Word).Distinct();

    /// <summary>What a word means to somebody who plays this faction, or to anybody when it is -1.</summary>
    public static string About(Word w, GameData data, int faction)
    {
        string Name(int entity) => data.Entities[entity].Name;
        string All(System.Func<FactionDef, int> which) => faction >= 0 ? A(Name(which(data.Factions[faction]))) : A(string.Join(", ", data.Factions[..^1].Select(f => Name(which(f)))) + " or " + Name(which(data.Factions[^1])));
        string s = w.About;
        if (s.Contains("{hq}")) s = s.Replace("{hq}", faction >= 0 ? The(Name(data.Factions[faction].Hq)) : "your main building");
        if (s.Contains("{supply}")) s = s.Replace("{supply}", All(f => f.Supply));
        if (s.Contains("{refinery}")) s = s.Replace("{refinery}", All(f => f.Refinery));
        if (s.Contains("{crystal}")) s = s.Replace("{crystal}", A(Name(data.Factions[^1].Supply)));
        if (s.Contains("{cell}")) s = s.Replace("{cell}", The(Name(data.Factions[0].Hq)));
        return char.ToUpperInvariant(s[0]) + Regex.Replace(s[1..], @"(?<=\. )[a-z]", m => m.Value.ToUpperInvariant());
    }

    /// <summary>"a Rose Garden", "an Otomo Worker".</summary>
    public static string A(string name) => name.StartsWith("The ") ? name : ("AEIOU".Contains(name[0]) ? "an " : "a ") + name;
    /// <summary>"the World Tree", but not "the The Cell".</summary>
    public static string The(string name) => name.StartsWith("The ") ? name : "the " + name;
}
