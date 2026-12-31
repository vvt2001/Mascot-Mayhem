# Mascot Mayhem

![Title screen: Promise and Advent mascots fighting behind the menu](docs/images/title.png)

A real-time strategy game in which the mascots of **hololive English** go to war. Mine Penlight, draw Kirameki, raise an army of rats, clocks, puppies and gremlins, and flatten every building the other side owns.

It plays like the classics: the rules and numbers follow *StarCraft: Brood War*, drawn as chunky 2.5D pixel art on a flowery steppe.

> **Status: early prototype.** All three factions are playable against the computer. There is no multiplayer and no music yet. A ready-to-play download will appear under [Releases](../../releases) once the game reaches version 1. Until then you can [run it from source](#run-it-from-source).

## Three factions

![Choosing a faction](docs/images/factions.png)

| | How it fights | Who fights |
|---|---|---|
| **Advent** | The swarm that never stops. Whole waves hatch at once, wounds close on their own, and its purple Gloom creeps across the map. | Ruffians, Pebbles, Jailbirds, Novelites, Novelknights |
| **Justice** | Law, order and big guns. It shoots from far away, repairs what breaks, and ends arguments with the Final Verdict. | Otomos on foot, Gremlins in mechs, Chattinis in the air, Rosarians as artillery |
| **Promise** | Few, proud and full of hope. Shields heal by themselves, buildings arrive on their own, and its casters call storms, steal minds and stop time. | Brats, Kronies, IRyStocrats, Hoomans, Saplings, Sanallites |

Every mascot attacks in its own way. Brats bite, Kronies throw time off their own clock face, Medics wind you up again with a clockwork key, and a Sanallite bakes buns that run at the enemy and burst.

![A Promise base](docs/images/promise-base.png)

![Promise attacks an Advent outpost](docs/images/battle.png)

## What is in it

- Three full tech trees with their own units, buildings, spells and upgrades
- Four maps for 2 to 8 players, free for all or in two teams
- A computer opponent with four levels, from Easy to Insane
- Fog of war, high ground, hidden units, transports, and an alarm on the minimap when somebody is in trouble
- Saved games, automatic saves, and replays you can jump around in
- A mode to sit back and watch the computer play itself

## Run it from source

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Godot 4.8, .NET edition](https://godotengine.org/download).

1. Download or clone this repository.
2. Open `godot/project.godot` in Godot and wait until it has imported the pictures and sounds.
3. Press `F5`.

## Controls

| Key | Does |
|---|---|
| Left click, drag | Select |
| Right click | Move, attack, harvest, board, follow |
| `A` + click | Attack everything on the way |
| `B` / `V` | Basic / advanced buildings (with a worker selected) |
| `Ctrl` + number, number | Set a group, pick it |
| `Space` | Jump to the last alarm |
| `Shift` | Queue orders |
| `F5` / `F10` | Quick save / pause |

Everything else is on the command card at the lower right. Point at a button to see what it does, what it costs and which key it has.

## For developers

The rules live in `src/Game.Sim`, plain C# without the engine and without floating point, so the same orders always give the same match. That is what makes replays work, and later multiplayer. Godot only draws the picture and takes the input.

The sprites are rendered from small 3D models written in code, and the sounds are synthesised by a script; both are in `art-src`. All numbers are in `godot/data/game.json`.

```
dotnet test src/Game.Tests -c Release
```

[docs/DEV.md](docs/DEV.md) (in Vietnamese) describes the project in detail: the folders, the tools, and the full tables of units, buildings, spells and upgrades next to their Brood War counterparts.

## Fan work

Mascot Mayhem is an unofficial, free fan game. It is not made, endorsed or sponsored by COVER Corp. hololive production, its talents, mascots, names and logos belong to COVER Corp. *StarCraft* belongs to Blizzard Entertainment; this game uses none of its art, sound or code.
