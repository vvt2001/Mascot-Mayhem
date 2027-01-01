using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>A word that means nothing to somebody new. Icon is a picture in res://art or "". In About, {hq}, {supply}, {refinery} and {crystal} stand for names of buildings.
/// Pattern finds the word in other texts; if it has a group, only that part is meant. Vietnamese is the same for texts in that language.</summary>
public sealed record Word(string Name, string Icon, string About, string Pattern, string Vietnamese);

/// <summary>The words of the game and what they mean, for the boxes next to the texts they are used in and for the list under HOW TO PLAY.</summary>
public static class Words
{
    /// <summary>The colour of a word that can be explained.</summary>
    public static readonly Color Lit = new("8fe8ff");

    public static readonly Word[] All =
    [
        new("Penlight", "hud/res_penlight", "Pays for nearly everything. Workers harvest it and carry it to {hq}.", @"\bPenlights?\b", @"\bPenlight\b"),
        new("Kirameki", "hud/res_kirameki", "Pays for stronger units and upgrades. Build {refinery} on a Kirameki Spring and send 3 workers.", @"\bKirameki\b(?! (?:Pump|Well))", @"\bKirameki\b(?! (?:Pump|Well|Spring))"),
        new("Supply", "hud/res_supply", "Used by units. The counter shows used and total. {supply} adds 8, up to 200 (1000 on Encore).", @"\b[Ss]upply\b", @"\b[Dd]ân số\b"),
        new("Energy", "ui/badge_energy", "Used up by special abilities. Recharges over time.", @"\b[Ee]nergy\b(?! Drink)", @"\b[Nn]ăng lượng\b"),
        new("Shield", "hud/halo", "Absorbs damage before health does, and recharges by itself.", @"\b[Ss]hields?\b", @"\b[Kk]hiên\b"),
        new("Armor", "hud/hold", "Every hit does that much less damage.", @"\b[Aa]rmor\b", @"\b[Gg]iáp\b"),
        new("Splash", "hud/attack", "Also damages units around the target.", @"\bSplash\b", @"\b[Ss]át thương lan\b"),
        new("Hidden", "hud/cloak", "Cannot be seen or attacked unless a Lookout is nearby.", @"\b([Hh]idden|[Ii]nvisible|[Cc]loaked|[Bb]urrowed)\b", @"\b(?:[Tt]àng hình|[Ẩẩ]n dưới đất)\b"),
        new("Lookout", "ui/badge_sight", "Reveals hidden units nearby. Without one you cannot attack them.", @"(?<!Hooman )\bLookouts?\b", @"\b[Tt]rinh sát\b"),
        new("Rally point", "hud/rally", "New units go there on their own. To set it, select the building and right click a place.", @"\b[Rr]ally point\b", @"\b[Đđ]iểm tập kết\b"),
        new("Add-on", "hud/land", "Built on the right side of a building. Unlocks more units or upgrades.", @"\b[Aa]dd-ons?\b", @"\b[Nn]hà phụ\b"),
        new("Hatchling", "hud/larva", "All Advent units hatch from them. {cell} gets a new one every 14 s, up to 3.", @"\b[Hh]atchlings?\b", @"\b[Hh]atchling\b"),
        new("Gloom", "", "Dark ground around Advent buildings. Advent builds on it, other factions cannot.", @"\bGloom\b", @"\bGloom\b"),
        new("Familiar", "pets/squeaks_small", "A small creature, asleep near every base. Gives a gift when beaten.", @"\bFamiliars?\b", @"\bFamiliar\b"),
        new("Myth", "pets/bloop_small", "A giant creature with 4 skills, in the middle of the map. Gives a strong gift when beaten.", @"\bMyths?\b", @"\bMyth\b"),
        new("Power", "", "Most Promise buildings only work near {crystal}.", @"\b(?:[Nn]eeds|No|the|[Gg]ives) (power)\b", @"(?<!giật )\bđiện\b"),
        new("Mascots and machines", "", "Some abilities affect only mascots, others only machines. Some units are both.", @"\b(?:[Mm]ascot|[Mm]achine)s?\b(?! (?:Annex|Shop))", @"\b(?:[Mm]ascot|(?:[Qq]uân|sửa|Sửa) (máy))\b"),
    ];

    private static readonly Regex[] English = [.. All.Select(w => new Regex(w.Pattern, RegexOptions.Compiled))], Translated = [.. All.Select(w => new Regex(w.Vietnamese, RegexOptions.Compiled))];
    private static Regex[] Patterns => Speech.Vietnamese ? Translated : English;

    public static Word? Find(string name) => All.FirstOrDefault(w => w.Name == name);

    /// <summary>Where words that can be explained stand in a line, from left to right.</summary>
    public static IEnumerable<(int From, int Length, Word Word)> Spots(string text) => Enumerable.Range(0, All.Length)
        .SelectMany(i => Patterns[i].Matches(text).Select(m => (m.Groups[^1].Success ? m.Groups[^1] : m) is var g ? (g.Index, g.Length, All[i]) : default)).OrderBy(s => s.Item1);

    /// <summary>Every one of them once, in the order in which they come up.</summary>
    public static IEnumerable<Word> In(string text) => Spots(text).Select(s => s.Word).Distinct();

    /// <summary>What a word means to somebody who plays this faction, or to anybody when it is -1.</summary>
    public static string About(Word w, GameData data, int faction)
    {
        string Name(int entity) => data.Entities[entity].Name;
        bool en = !Speech.Vietnamese;   // which has no "a" and no "the"
        string A(string name) => en ? Words.A(name) : name;
        string The(string name) => en ? Words.The(name) : name;
        string All(System.Func<FactionDef, int> which) => faction >= 0 ? A(Name(which(data.Factions[faction]))) : A(string.Join(", ", data.Factions[..^1].Select(f => Name(which(f)))) + Speech.In(" or ") + Name(which(data.Factions[^1])));
        string s = Speech.In(w.About);
        if (s.Contains("{hq}")) s = s.Replace("{hq}", faction >= 0 ? The(Name(data.Factions[faction].Hq)) : Speech.In("your main building"));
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
