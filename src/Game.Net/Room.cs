using System;
using System.Linq;
using Game.Sim;

namespace Game.Net;

public enum SeatKind { Open, Closed, Person, Computer }

/// <summary>A place at the table. Faction: -1 for a random one. Team: 0 or 1, counts only with teams. Level: of a computer player. Ping: thousandths of a second there and back.</summary>
public sealed record Seat(SeatKind Kind, string Name = "", int Faction = -1, int Team = 0, bool Ready = false, int Level = (int)AiLevel.Normal, int Ping = 0)
{
    public bool Taken => Kind is SeatKind.Person or SeatKind.Computer;
}

/// <summary>What everybody sees before a match. Only the host changes it; the others ask.</summary>
public sealed record Room(string Name, MapKind Map, bool Pets, bool Teams, bool Playing, Seat[] Seats)
{
    public static Room New(string name, MapKind map, bool pets, bool teams) => new(name, map, pets, teams, false, Chairs([], map));

    /// <summary>As many seats as the map has room for. Whoever sits stays, in the same team, and moves up when a seat goes away. When only one team is left on other seats, the players are dealt to both again.</summary>
    public static Seat[] Chairs(Seat[] old, MapKind map)
    {
        int n = MapData.PlayersOn(map);
        Seat[] kept = old.Length <= n ? old : [.. old.Where(s => s.Kind == SeatKind.Person), .. old.Where(s => s.Kind == SeatKind.Computer), .. old.Where(s => !s.Taken)];
        Seat[] seats = [.. Enumerable.Range(0, n).Select(i => i < kept.Length ? kept[i] : new Seat(SeatKind.Open))];
        int dealt = 0;
        return old.Length == n || seats.Where(s => s.Taken).Select(s => s.Team).Distinct().Count() > 1 ? seats : [.. seats.Select(s => s.Taken ? s with { Team = dealt++ % 2 } : s)];
    }

    /// <summary>Where the next one goes: the team with fewer players, the first when they are even.</summary>
    public int NextTeam => Seats.Count(s => s.Taken && s.Team == 0) > Seats.Count(s => s.Taken && s.Team == 1) ? 1 : 0;

    public int Persons => Seats.Count(s => s.Kind == SeatKind.Person);

    /// <summary>Why the match cannot begin yet, or "".</summary>
    public string Trouble =>
        Seats.Count(s => s.Taken) < 2 ? "Needs 2 players: wait for someone, or add a computer player"
        : Teams && Seats.Length > 2 && Seats.Where(s => s.Taken).Select(s => s.Team).Distinct().Count() < 2 ? "Both teams need a player"
        : Seats.FirstOrDefault(s => s.Kind == SeatKind.Person && !s.Ready) is { } slow ? $"{slow.Name} is not ready" : "";
}
