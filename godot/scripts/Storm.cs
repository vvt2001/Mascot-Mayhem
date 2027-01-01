using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>
/// One match by lot after the other, much faster than anybody could watch, with units of all kinds, senseless orders, clicks and keys at random:
/// to find whatever the picture, the console or the sounds cannot cope with. The rules alone are tested the same way by the storm in Game.Bench.
/// Run with: -- --storm=50 [--seed=1]
/// </summary>
public sealed class Storm(Main main)
{
    private static readonly Key[] Keys = [Key.Q, Key.W, Key.E, Key.A, Key.S, Key.D, Key.Z, Key.X, Key.C, Key.B, Key.V, Key.H, Key.P, Key.M, Key.T, Key.R, Key.F, Key.G, Key.Key1, Key.Key2, Key.Key3, Key.Space, Key.Tab, Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.Backspace];

    public async Task Run(int seconds, int seed)
    {
        ulong end = Time.GetTicksMsec() + (ulong)seconds * 1000;
        int matches = 0, ticks = 0, bad = 0;
        var known = new HashSet<string>();
        main.GetWindow().Size = new Vector2I(1600, 900);
        for (; Time.GetTicksMsec() < end; seed++, matches++)
        {
            var errors = new Errors();
            OS.AddLogger(errors);
            string what = "";
            try
            {
                var dice = new Random(seed);
                var s = new Setup(dice.Next(main.Data.Factions.Length), Setup.Random, dice.Next(6) == 0, Enum.GetValues<MapKind>()[dice.Next(4)], 2 * dice.Next(1, 5), dice.Next(3) == 0, Pets: dice.Next(4) > 0);
                main.StartMatch(s);
                what = $"seed {seed}: {s.Map}, {string.Join("", main.Match.Start.Factions)}{(s.Teams ? ", teams" : "")}{(s.Demo ? ", watched" : "")}";
                main.Running = main.Control.EdgeScroll = false;
                ticks += await Play(dice, end);
                if (main.Broken) throw new InvalidOperationException("The rules failed, see above");
            }
            catch (Exception e) { GD.PrintErr($"{what}, tick {main.Sim.Tick}: {e}"); bad++; }
            OS.RemoveLogger(errors);
            if (errors.Count > 0) { bad++; if (known.Add(errors.First)) GD.Print($"ERROR {what}, tick {main.Sim.Tick}, {errors.Count} times: {errors.First}"); }
        }
        GD.Print($"STORM {matches} matches, {ticks / (60 * Sim.TicksPerSecond)} minutes played, {bad} with errors");
        Sound.Hush();
        main.ShowMenu();
        await main.ToSignal(main.GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        main.GetTree().Quit(bad == 0 ? 0 : 1);
    }

    private async Task<int> Play(Random dice, ulong end)
    {
        var orders = new List<Command>();
        Match match = main.Match;
        for (int t = 0; t < 5000 && main.Match == match && main.Sim.Winner == -1 && Time.GetTicksMsec() < end; t++)
        {
            orders.Clear();
            Monkey.Play(main.Sim, 0, dice, orders);
            foreach (Command c in orders) main.Send(c);
            main.Running = true;
            main.TickOnce();
            main.Running = false;
            if (t % 5 != 0) continue;
            if (dice.Next(4) == 0) Choose(main, dice);
            if (dice.Next(10) == 0) main.World.Focus(new Vector3(dice.Next(main.Sim.Map.Size), 0, dice.Next(main.Sim.Map.Size)));
            if (dice.Next(3) == 0) Touch(main, dice);
            await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
            if (main.Hud is { OverlayShown: true } && main.Sim.Winner == -1) { if (main.Paused) main.Hud.TogglePause(); if (main.Hud.OverlayShown) break; }
        }
        return main.Sim.Tick;
    }

    /// <summary>All kinds of selections, of one's own and of others.</summary>
    internal static void Choose(Main main, Random dice)
    {
        Entity[] all = [.. main.Sim.Entities.Where(e => e.Alive && e.Container == 0 && (dice.Next(8) == 0 || e.Owner == main.Human))];
        if (all.Length == 0) return;
        Entity one = all[dice.Next(all.Length)];
        main.Control.Selection.Clear();
        main.Control.Selection.AddRange(one.Owner != main.Human || dice.Next(3) == 0 ? [one.Id] : all.Where(e => e.Owner == main.Human && (e.Def == one.Def || dice.Next(4) == 0)).Take(dice.Next(1, 25)).Select(e => e.Id));
        if (dice.Next(2) == 0) main.World.Focus(main.World.At(one.Pos));
    }

    internal static void Touch(Main main, Random dice)
    {
        Viewport v = main.GetViewport();
        if (dice.Next(2) == 0)
        {
            Key k = Keys[dice.Next(Keys.Length)];
            (bool ctrl, bool shift) = (dice.Next(6) == 0, dice.Next(6) == 0);
            foreach (bool down in (bool[])[true, false]) v.PushInput(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down, CtrlPressed = ctrl, ShiftPressed = shift }, true);
            return;
        }
        Vector2 a = Any(), b = dice.Next(4) == 0 ? Any() : a;
        MouseButton button = dice.Next(3) == 0 ? MouseButton.Right : MouseButton.Left;
        v.PushInput(new InputEventMouseMotion { Position = a, GlobalPosition = a }, true);
        v.PushInput(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = button, Pressed = true }, true);
        if (a != b) v.PushInput(new InputEventMouseMotion { Position = b, GlobalPosition = b, Relative = b - a, ButtonMask = button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right }, true);
        v.PushInput(new InputEventMouseButton { Position = b, GlobalPosition = b, ButtonIndex = button, Pressed = false }, true);
        Vector2 Any() => new((float)dice.NextDouble() * main.Control.Size.X, (float)dice.NextDouble() * main.Control.Size.Y);
    }
}
