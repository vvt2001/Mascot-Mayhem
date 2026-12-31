using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Sim;
using Xunit;
using GameSim = Game.Sim.Sim;

namespace Game.Tests;

/// <summary>Saving, loading and replaying matches.</summary>
public abstract class MatchTests
{
    protected static readonly GameData Data = GameData.Parse(File.ReadAllText("game.json"));

    protected static MatchStart Start(MapKind map, int players, bool teams = false, bool person = false, int level = 2) =>
        new(map, 77, [.. Enumerable.Range(0, players).Select(p => p % (players == 2 ? 2 : 3))], teams ? [.. Enumerable.Range(0, players).Select(p => p * 2 / players)] : null, [.. Enumerable.Range(0, players).Select(p => person && p == 0 ? -1 : level)]);

    /// <summary>A restless person: trains, builds nothing clever, and chases units about. Does not touch the dice of the match.</summary>
    private static void Play(GameSim sim, Random dice, List<Command> orders)
    {
        if (sim.Tick % 24 != 0) return;
        Entity[] own = [.. sim.Entities.Where(e => e.Alive && e.Owner == 0)];
        foreach (Entity e in own.Where(e => e.Def.IsHq)) orders.Add(new Command { Player = 0, Type = CommandType.Train, Units = [e.Id], Def = sim.FactionOf(0).Worker });
        int[] some = [.. own.Where(e => e.IsUnit && dice.Next(3) == 0).Select(e => e.Id)];
        if (some.Length > 0) orders.Add(new Command { Player = 0, Type = dice.Next(2) == 0 ? CommandType.AttackMove : CommandType.Gather, Units = some, Pos = GameSim.CellCenter(dice.Next(20, 100), dice.Next(20, 100)), Queued = dice.Next(4) == 0 });
        // What was handed over may be used again afterwards: the record must not depend on it.
        if (some.Length > 3) some[0] = some[1];
    }

    protected static List<ulong> Run(Match m, int ticks, Random? person = null)
    {
        var hashes = new List<ulong>();
        var orders = new List<Command>();
        for (int i = 0; i < ticks; i++)
        {
            orders.Clear();
            if (person != null) Play(m.Sim, person, orders);
            m.Tick(orders);
            if (m.Sim.Tick % 24 == 0) hashes.Add(m.Sim.Hash());
        }
        return hashes;
    }

    protected static void GoesOn(MapKind map, int players, bool teams, int ticks)
    {
        MatchStart start = Start(map, players, teams);
        var match = new Match(Data, start);
        Run(match, ticks);
        byte[] state = MatchFile.Unpack(MatchFile.Pack(match.Save()));
        Match loaded = Match.Resume(Data, start, state, match.Log.Copy(), false);
        Assert.Equal(match.Sim.Hash(), loaded.Sim.Hash());
        Assert.NotSame(match.Sim, loaded.Sim);
        Assert.Same(match.Sim.Map, loaded.Sim.Map);
        Assert.All(loaded.Sim.Entities.Where(e => e.Def != null), e => Assert.Same(Data.Entities[e.Def.Index], e.Def));
        if (teams) Assert.Same(loaded.Sim.Players[0].Vision, loaded.Sim.Players[1].Vision);
        Assert.NotSame(loaded.Sim.Players[0].Vision, loaded.Sim.Players[^1].Vision);
        Assert.True(match.Sim.Players.Zip(loaded.Sim.Players).All(p => p.First.Vision.SequenceEqual(p.Second.Vision)));
        Assert.Equal(Run(match, 4000), Run(loaded, 4000));
    }

}

// Every class runs on a thread of its own.
public class DuetSaveTests : MatchTests { [Fact] public void A_loaded_match_goes_on_exactly_as_the_saved_one() => GoesOn(MapKind.Duet, 2, false, 9000); }
public class TeamSaveTests : MatchTests { [Fact] public void A_loaded_match_goes_on_exactly_as_the_saved_one() => GoesOn(MapKind.Quartet, 4, true, 7000); }
public class BigSaveTests : MatchTests { [Fact] public void A_loaded_match_goes_on_exactly_as_the_saved_one() => GoesOn(MapKind.GrandLive, 8, false, 7000); }

public class ReplayTests : MatchTests
{
    [Fact]
    public void The_record_of_a_person_replays_the_same_match()
    {
        MatchStart start = Start(MapKind.Duet, 2, person: true, level: 1);
        var match = new Match(Data, start);
        List<ulong> played = Run(match, 8000, new Random(3));
        Assert.True(match.Log.Count > 300);

        using var file = new MemoryStream();
        new MatchFile(new MatchInfo { Start = start, Ticks = match.Sim.Tick, Hash = match.Sim.Hash() }, match.Log, [], []).Write(file);
        file.Position = 0;
        MatchFile read = MatchFile.Read(file);
        var replay = new Match(Data, read.Info.Start, read.Log);
        Assert.Equal(played, Run(replay, 8000));
        Assert.Equal(read.Info.Hash, replay.Sim.Hash());
        Assert.Equal(match.Log.Count, replay.Log.Count);
    }

    [Fact]
    public void A_replay_jumps_to_any_moment()
    {
        MatchStart start = Start(MapKind.Duet, 2, person: true, level: 1);
        var match = new Match(Data, start);
        List<ulong> played = Run(match, 7200, new Random(5));
        var playback = new Playback(Data, start, match.Log, 7200);
        foreach (int second in new[] { 200, 40, 299, 61, 300, 0, 119 })
        {
            Match at = playback.At(second * 24);
            Assert.Equal(second * 24, at.Sim.Tick);
            if (second > 0) Assert.Equal(played[second - 1], at.Sim.Hash());
            Assert.Equal(played.Skip(second).Take(20), Run(at, Math.Min(480, 7200 - second * 24)));
        }
        Assert.Equal(7200, playback.Ready);
        Assert.Equal(7200, playback.At(99999).Sim.Tick);
        int asked = 0;
        Assert.True(playback.At(7100, _ => ++asked > 5).Sim.Tick < 7100);
    }

}

public class ReplayAfterLoadingTests : MatchTests
{
    [Fact]
    public void A_match_that_was_saved_and_loaded_has_a_complete_record()
    {
        MatchStart start = Start(MapKind.Quartet, 4, person: true);
        var first = new Match(Data, start);
        Run(first, 3000, new Random(1));
        Match second = Match.Resume(Data, start, first.Save(), first.Log.Copy(), false);
        Run(first, 500, new Random(9));   // goes on without a trace in the loaded one
        Run(second, 3000, new Random(2));
        var replay = new Match(Data, start, second.Log);
        Run(replay, 6000);
        Assert.Equal(second.Sim.Hash(), replay.Sim.Hash());
    }

}

public class MatchFileTests : MatchTests
{
    [Fact]
    public void Files_that_are_no_matches_are_refused()
    {
        MatchStart start = Start(MapKind.Duet, 2);
        using var file = new MemoryStream();
        var match = new Match(Data, start);
        new MatchFile(new MatchInfo { Kind = "save", Name = "Café ½", Start = start, Picture = [1, 2, 3], Winner = -2 }, match.Log, match.Save(), [7]).Write(file);
        byte[] whole = file.ToArray();
        MatchFile read = MatchFile.Read(new MemoryStream(whole));
        Assert.Equal("Café ½", read.Info.Name);
        Assert.Equal([1, 2, 3], read.Info.Picture);
        Assert.Equal([7], read.View);
        Assert.Equal(-2, MatchFile.ReadInfo(new MemoryStream(whole)).Winner);
        Assert.Throws<InvalidDataException>(() => MatchFile.ReadInfo(new MemoryStream([1, 2, 3])));
        Assert.Throws<InvalidDataException>(() => MatchFile.ReadInfo(new MemoryStream(new byte[500])));
        foreach (int cut in new[] { 9, 40, 300, whole.Length / 2, whole.Length - 1 }) Assert.Throws<InvalidDataException>(() => MatchFile.Read(new MemoryStream(whole[..cut])));
        Assert.Equal(16, MatchFile.Rules("{}").Length);
        Assert.NotEqual(MatchFile.Rules("{}"), MatchFile.Rules("{ }"));
    }
}
