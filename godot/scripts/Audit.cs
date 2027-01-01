using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Godot;
using GameSim = Game.Sim.Sim;

namespace HoloRts;

/// <summary>Watches a match between two computers and counts what looks wrong in the animation of units: legs that move on the spot, units that slide, look the wrong way,
/// flicker between two pictures or jump. Start Godot with --headless --fixed-fps 60 -- --audit=40000 --faction=0 --versus=1 (the number: game ticks).</summary>
public sealed class Audit(GameSim sim)
{
    private const int Window = 36;   // frames, 0.6 s
    private enum Pose { Still, Walk, Act }
    private struct Track
    {
        public int Id, Frames, Since;   // Since: frames in this pose
        public Pose Pose, Before;
        public int BeforeFrames, Direction, OldDirection, TurnedAt;
        public Vector2 Last;
        public float Height;
        public bool Aimed;
        public int Away;   // looks in a row, 0.2 s apart, in which it stood with its back to an enemy
    }

    private readonly Track[] _tracks = new Track[GameSim.MaxEntities];
    private readonly Vector2[,] _path = new Vector2[GameSim.MaxEntities, Window];
    private readonly byte[,] _poses = new byte[GameSim.MaxEntities, Window];
    private readonly Dictionary<(string What, string Who), (int Count, string First)> _found = [];
    private readonly Dictionary<string, long> _seen = [];

    private void Found(string what, Entity e)
    {
        _found.TryGetValue((what, e.Def.Id), out (int Count, string First) f);
        _found[(what, e.Def.Id)] = (f.Count + 1, f.Count == 0 ? $"tick {sim.Tick} id {e.Id} {e.Order.Type} at {e.Pos.X.Raw >> 16},{e.Pos.Y.Raw >> 16}" : f.First);
    }

    private static int Between(int a, int b) { int d = Math.Abs(a - b) % 8; return Math.Min(d, 8 - d); }
    private static float Off(Vector2 way, int direction) => Mathf.Abs(Mathf.Wrap(Mathf.RadToDeg(way.Angle()) - direction * 45, -180, 180));

    /// <summary>One unit in one frame, as it is drawn.</summary>
    public void Note(Entity e, int frame, int direction, Vector3 at)
    {
        ref Track t = ref _tracks[e.Slot];
        var here = new Vector2(at.X, e.Def.Flying ? (e.PrevPos.Y.Raw + e.Pos.Y.Raw) / 131072f : at.Z);
        if (e.Def.Flying) here.X = (e.PrevPos.X.Raw + e.Pos.X.Raw) / 131072f;
        Pose pose = frame < 2 ? Pose.Still : frame < 6 ? Pose.Walk : Pose.Act;
        _seen[e.Def.Id] = _seen.GetValueOrDefault(e.Def.Id) + 1;
        if (t.Id != e.Id || (here - t.Last).Length() > 3)   // new, or it came out of a transport or a tunnel
            t = new Track { Id = e.Id, Pose = pose, Before = pose, BeforeFrames = 1000, Direction = direction, OldDirection = direction, TurnedAt = -1000, Last = here, Height = at.Y };
        else if ((here - t.Last).Length() > 0.8f) Found("jumps", e);
        if (e.Def.Flying && Mathf.Abs(at.Y - t.Height) > 0.2f) Found("jumps up or down", e);
        t.Last = here; t.Height = at.Y;

        if (pose != t.Pose)
        {
            if (t.Since <= 6 && t.Before == pose && t.BeforeFrames > 6 && t.Pose != Pose.Act) Found(t.Pose == Pose.Walk ? "one step and back" : "stops for a moment while walking", e);
            (t.Before, t.BeforeFrames, t.Pose, t.Since) = (t.Pose, t.Since, pose, 0);
        }
        t.Since++;
        if (direction != t.Direction)
        {
            if (direction == t.OldDirection && t.Frames - t.TurnedAt < 18) Found(Between(direction, t.Direction) > 1 ? "looks away and back" : "wavers between two directions", e);
            (t.OldDirection, t.Direction, t.TurnedAt) = (t.Direction, direction, t.Frames);
        }

        int now = t.Frames % Window;
        if (t.Frames >= Window && t.Frames % 6 == 0)
        {
            Vector2 way = here - _path[e.Slot, now];
            int walks = 0, still = 0;
            float far = 0;   // a worker who turns around at its base ends where it began, but was somewhere else meanwhile
            for (int k = 0; k < Window; k++) far = Mathf.Max(far, (here - _path[e.Slot, k]).Length());
            for (int k = 0; k < Window; k++) { if (_poses[e.Slot, k] == (byte)Pose.Walk) walks++; if (_poses[e.Slot, k] == (byte)Pose.Still) still++; }
            bool faces = e.Windup > 0 || sim.Get(e.Target) is { } enemy && enemy != e && Off(new Vector2((enemy.Pos - e.Pos).X.Raw, (enemy.Pos - e.Pos).Y.Raw), direction) < 60;   // jostled in a fight
            bool mines = e.Order.Type is OrderType.Gather or OrderType.Build or OrderType.Repair;
            if (walks == Window && !e.Def.Flying && far < 0.15f) Found("walks on the spot", e);
            if (still == Window && !e.Def.Flying && way.Length() > 0.35f) Found("slides", e);
            if (t.Frames - t.TurnedAt > Window && way.Length() > 0.25f && t.Pose != Pose.Act && !faces && Off(way, direction) > 60) Found(mines ? "goes backwards (at work)" : "goes backwards", e);
        }
        if (t.Frames % 12 == 0)
        {
            t.Away = pose == Pose.Still && e.Target == 0 && e.Order.Type is OrderType.None or OrderType.Hold && Nearest(e) is { } other && Off(new Vector2((other.Pos - e.Pos).X.Raw, (other.Pos - e.Pos).Y.Raw), direction) > 90 ? t.Away + 1 : 0;
            if (t.Away == 5) Found("stands with its back to an enemy", e);
        }
        _path[e.Slot, now] = here;
        _poses[e.Slot, now] = (byte)pose;
        t.Frames++;

        // The last moment before a hit
        if (e.Windup > 0 && sim.Get(e.Target) is { } foe)
        {
            FixVec2 to = foe.Pos - e.Pos;
            var aim = new Vector2(to.X.Raw / 65536f, to.Y.Raw / 65536f);
            if (!t.Aimed && !foe.IsBuilding && aim.Length() > 0.5f && Off(aim, direction) > 60) Found("aims without looking", e);
            t.Aimed = true;
        }
        else t.Aimed = false;
    }

    private Entity? Nearest(Entity e) => sim.Entities.Where(o => o.Alive && o.IsUnit && !o.Inside && sim.Hostile(e.Owner, o.Owner) && (o.Pos - e.Pos).LengthSquared < Fix.FromInt(64) && sim.IsVisible(e.Owner, o)).MinBy(o => (o.Pos - e.Pos).LengthSquared.Raw);

    public void Report()
    {
        foreach (var g in _found.GroupBy(f => f.Key.What).OrderBy(g => g.Key))
        {
            GD.Print($"== {g.Key}: {g.Sum(f => f.Value.Count)}");
            foreach (((_, string who), (int count, string first)) in g.OrderByDescending(f => f.Value.Count).Take(12)) GD.Print($"   {who,-20} {count,6}  {count * 3600f / _seen[who],6:F2} a minute   first: {first}");
        }
        GD.Print($"seen: {string.Join(", ", _seen.OrderBy(s => s.Key).Select(s => $"{s.Key} {s.Value / 3600f:F0}"))} (minutes)");
    }
}
