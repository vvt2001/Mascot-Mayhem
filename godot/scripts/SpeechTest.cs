using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Sim;

namespace HoloRts;

public partial class SelfTest
{
    /// <summary>For --lang=vi: the texts that hardly ever come up, which the other tests may not get to see.</summary>
    private void Translated()
    {
        Speech.Unknown.Clear();
        int all = 0;
        string[] names = [.. main.Data.Entities.Select(d => d.Name).Concat(main.Data.Upgrades.Select(u => u.Name)).Concat(main.Data.Abilities.Select(a => a.Name)).Concat(main.Data.Pets.Kinds.SelectMany(p => p.Skills.Select(s => s.Name).Append(p.Name).Append(p.Gift))).OrderByDescending(n => n.Length)];
        var mixed = new List<string>();
        string[] english = [.. names.Where(n => Speech.In(n) != n)];
        var kept = new Regex($@"(?<!\w)(?:{string.Join('|', english.Select(Regex.Escape))}|Riflem[ae]n|Flamers?|(?<!& )Gloom|[Hh]atchlings?)(?!\w)");
        var left = new HashSet<string>();
        void Say(string text)
        {
            all++;
            string said = Speech.In(text);
            if (kept.IsMatch(said)) left.Add(said);
            foreach (string name in names) said = said.Replace(name, "", System.StringComparison.OrdinalIgnoreCase);
            if (Regex.IsMatch(said, @"\b(?:the|an?|of|to|is|are|and|with|for|your|you|from|in|on|at|it|its|by|all|or|not|no|units?|until|then)\b", RegexOptions.IgnoreCase)) mixed.Add($"{text} > {Speech.In(text)}");
        }
        foreach (EntityDef d in main.Data.Entities.Where(d => d.Name != "Penlight"))
        {
            foreach (string line in main.Control.Purpose(d).Split('\n').Append(d.Tip)) Say(line);
            foreach (string text in (string[])[$"Requires {d.Name}", $"Select where to build {Words.A(d.Name)}", $"{d.Name} complete", $"Cannot build {d.Name}", $"{d.Name} cannot land there", $"Bake {d.Name}", $"Raise {d.Name}", $"UNFINISHED {d.Name.ToUpperInvariant()}",
                $"Select {Words.A(d.Name)}", $"Select the {d.Name}", $"Train {Words.A(d.Name)}: {d.Cost} Penlight", $"Not enough supply: build another {d.Name}", $"Not enough supply: hatch another {d.Name}", $"Requires the add-on {d.Name}",
                $"Select Penlight or {Words.A(d.Name)}", $"The enemy has taken control of your {d.Name}!", $"No power here: place it near a {d.Name}", $"{d.Name} must be placed on Gloom", $"{d.Name} must be placed on a Kirameki Spring"]) Say(text);
        }
        foreach (UpgradeDef u in main.Data.Upgrades) { Say(u.Tip); Say($"Research complete: {u.Name}"); Say($"Research complete: {u.Name} 2"); Say($"Requires research: {u.Name} ({main.Data.Entities[u.Building].Name})"); Say($"{u.Tip}\nTime: 90 s"); }
        foreach (AbilityDef a in main.Data.Abilities) foreach (string target in (string[])["select a place", "select an enemy unit", "select an enemy unit with energy", "select an enemy ground unit", "select an enemy machine", "select a Hall of Justice below 50% health",
            "select one of your own ground units", "select a damaged building or machine of yours", "select a friendly unit", "select an enemy", "select a unit"]) { Say($"{a.Name}: {target}"); Say(a.Tip); }
        foreach (PetDef p in main.Data.Pets.Kinds)
        {
            foreach (string text in (string[])[p.Tip, $"{p.Gift}: {p.Tip}", $"Myth approaching: {p.Name} arrives in 40 s", $"{p.Name} has arrived. Beat it to claim {p.Gift}", $"{p.Name} is asleep near your base", $"{p.Name} is beaten. Stand at its box for 3 s to open it",
                $"The enemy has beaten {p.Name}. You can still claim its box!", $"{p.Name} is beaten. Pick up its box", $"Gift claimed: {p.Gift}\n{p.Tip}", $"Gift claimed: {p.Gift} (F2 to use it)\n{p.Tip}", $"The enemy claimed {p.Gift}\n{p.Tip}", $"Nobody claimed {p.Name}'s box",
                $"{p.Gift} has expired", $"Fights for {p.Name}, 8 s left", $"{p.Gift}: select a place in your sight, away from buildings", $"Asleep near every base\n{p.Gift}: {p.Tip}\nBeat it, then pick up the box it drops\nNext: {p.Name} in 2:10",
                p.Giant ? $"{p.Gift}: {p.Tip}\nSkills: {string.Join(", ", p.Skills.Select(s => s.Name))}" : p.Gift]) Say(text);
            foreach (SkillDef s in p.Skills) { Say($"{s.Name}: {s.Tip}"); Say(s.Counter); Say($"{p.Name}: {s.Name}\n{s.Counter}"); }
        }
        foreach (string text in (string[])["Burrowed  Cloaked  Blinded", "Always hidden  Stunned 3 s", "In a bubble: break it 2 s", "Held by an arm: destroy it 2 s", "Frozen in time 30 s  Pushed back", "Deadline: loses 40% health in 6 s", "Energy Drink 12 s  Impounded 44 s  Sticky 20 s", "Cursed 9 s  Toxic 8 s  Shocked x3: less armor, slower attacks",
            "Barrier 250  Bookmarked", "Copy, expires in 50 s", "Expires in 50 s", "In Ink Fog: short range", "Bad Roll: cannot attack", "On fire: repair it before it burns down", "Armor: 1 +2\nSize: Large, air unit\nMascot and machine", "Damage: 20 +3 x2\nHits air units\nBest against small units:\n50% damage to medium, 25% to large\nRange: 12, minimum 2\nSplash, hurts friendly units too",
            "Stunned for 3 s: strike now", "No bubble for 3 s: takes more damage", "Depleted: workers bring back only 2 per trip", "Workers: 3/3", "Total: 12.5/20, max 200", "No Final Verdict is armed. Arm one in a Verdict Silo", "Full: holds 5 at most", "Supply limit of 200 reached", "Red (Justice) has been eliminated", "Your ally Teal is under attack!",
            "TEAM 2 WINS", "RED WINS", "Waiting for players to load:\nAnna", "Waiting for Anna\nThe match continues without them in 12 s", "Anna paused the match.\nEsc, then UNPAUSE", "A computer player replaces Anna", "Connection to the host lost\nThe match continues on this computer in 4 s", "Connecting to 10.0.0.2...", "3 open seats", "Could not save: disk",
            "Hatch Pebble pairs, 2 times: wait until you have 75 Penlight", "Hatch Novelites, 2 times: 50 Penlight each", "Crystal Sprout", "Abyss Tentacle: 50 Penlight", "Grand Prison: 150 Penlight, 100 Kirameki", "Train 2 more Otomo Riflemen", "Select your Otomo Riflemen"]) Say(text);
        string[] missing = [.. Speech.Unknown.Where(t => t is not ("A" or "Anna"))];
        Check(all > 1000 && missing.Length == 0, $"all of {all} texts are there in Vietnamese ({missing.Length}: {string.Join(" | ", missing.Take(40))})");
        Check(english.Length > 150 && left.Count == 0, $"and names are Vietnamese too, {english.Length} of them ({left.Count}: {string.Join(" | ", left.Take(40))})");
        Check(mixed.Count == 0, $"and none of them is half English ({mixed.Count}: {string.Join(" | ", mixed.Take(40))})");
    }
}
