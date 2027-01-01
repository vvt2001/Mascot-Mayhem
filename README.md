# Mascot Mayhem

![Title screen: Promise and Advent mascots fighting behind the menu](docs/images/title.png)

A real-time strategy game in which the mascots of **hololive English** go to war. Mine Penlight, draw Kirameki, raise an army of rats, clocks, puppies and gremlins, and flatten every building the other side owns.

It plays like the classics: the rules and numbers follow *StarCraft: Brood War*, drawn as chunky 2.5D pixel art on a flowery steppe. And then there are the **creatures**: they sleep all over the map, and whoever wakes and beats one gets a gift.

> **Status: Early Access 0.11.** All three factions are playable from start to finish, against the computer and with friends in the same network, but expect rough edges: balance is not final, playing over the internet is not there yet, and there is no music. If something breaks or just looks odd, please [open an issue](../../issues). After a crash, add the newest file from SETTINGS > LOG FOLDER.

## Three factions

![Choosing a faction](docs/images/factions.png)

| | How it fights | Who fights |
|---|---|---|
| **Advent** | Escaped prisoners in great numbers. Whole waves hatch at once, wounds close without any help, and its purple Gloom creeps across the map. | Ruffians, Pebbles, Jailbirds, Novelites, Novelknights |
| **Justice** | Law and order at long range. It has the strongest guns, repairs what breaks, and ends arguments with the Final Verdict. | Otomos on foot, Gremlins in mechs, Chattini in the air, Rosarians as artillery |
| **Promise** | Few and strong, led by the Council. Shields recharge by themselves, buildings finish without workers, and its casters call storms, control minds and stop time. | Brats, Kronies, IRyStocrats, Hoomans, Saplings, Sanallites |

Every mascot attacks in its own way. Brats swing a sword, Kronies throw time off their own clock face, Medics wind you up again with a clockwork key, and a Sanallite bakes buns that run at the enemy and burst.

![A Promise base](docs/images/promise-base.png)

![Promise attacks an Advent outpost](docs/images/battle.png)

## Creatures

Sixteen pets of the talents, and no two matches have the same ones: each draws four small ones, the **Familiars**, and three giant ones, the **Myths**, by lot. They belong to nobody, harm nobody and only strike back at the side that attacks them. A beaten creature leaves a gift box; the first side to touch it keeps what is inside.

- **Familiars** come every 3 minutes, one at the same distance from every base. Their gifts help at once or for 90 seconds: Penlight, healing, a crystal coat, night eyes, faster training and more.
- **Myths** come from minute 7 on, one at a time, in the middle between all bases, and are announced 40 seconds before. It takes about 30 supply to beat one, and its box has to be guarded for 3 seconds. Bloop and Bubba make an army stronger for the rest of the match, Kotori lets the fallen come back, Takodachi calls tentacles, Death-sensei finishes the weak.

**Every Myth fights in its own way**, with four skills of its own: Bloop rolls waves and catches units in bubbles, Bubba barks an army away and digs under it, Kotori sets the ground on fire and takes to the air, Takodachi opens gates into the void, whose arms hold units, and blinds them with ink, Death-sensei hands out deadlines and a final exam. Every skill shows on the ground before it strikes, and the message above the console says what helps against it. The fourth comes only once, when the Myth is in trouble.

`F1` shows which creatures are in the match, what everybody has and, with the mouse on a Myth, its skills. Attack a creature with `A` + click or a right click; nobody does it by mistake. CREATURES under the maps switches them off for a match without surprises.

## With others

2 to 8 players in the same network (LAN), each on a computer of their own, with computer players on the seats that stay empty.

1. Everybody starts the **same version** of the game and clicks **LAN MULTIPLAYER**.
2. One of them clicks **HOST GAME**, chooses the map and the rules, and adds computer players one by one with **ADD COMPUTER** (the **X** next to one takes it away). The first time Windows asks whether the game may use the network: click **Allow**, or nobody can come in. If it asks for which networks, tick both private and public ones, as Windows takes many networks at home for public.
3. The others see the game in their list and click **JOIN**. If it does not show up, they type the address that is on the screen of the host.
4. Everybody chooses a faction and clicks **READY**, and the host clicks **START**.

`Enter` writes to the others. `Esc` opens the menu while the battle goes on; from there each player can pause the match for everybody, three times. Whoever leaves a duel has lost it. In a bigger match a computer player takes over, also when the host leaves or a computer breaks down. A match with others cannot be saved, but it is recorded as a replay.

## What is in it

- In English and Vietnamese (**SETTINGS** > **LANGUAGE**)
- Five tutorials: one for people who have never played a strategy game, one for each faction, and one for Familiars and Myths
- Words such as Penlight, Kirameki or Supply are explained in a small box next to every text they are used in
- Three full tech trees with their own units, buildings, spells and upgrades
- Four maps for 2 to 8 players, free for all or in two teams, alone or with friends in the same network
- A computer opponent with four levels, from Easy to Insane
- Fog of war, high ground, hidden units, transports, and an alarm on the minimap when somebody is in trouble
- Saved games, automatic saves, and replays you can jump around in
- A table at the end of every match: units made, lost and beaten, buildings, resources
- A mode to sit back and watch the computer play itself

## Play

Builds for 64-bit Windows 10 and 11 are published as pre-releases under [Releases](../../releases). Unzip the whole folder and start `MascotMayhem.exe`; nothing has to be installed. The game has no paid signature, so Windows may show a blue "Windows protected your PC" window the first time: click **More info**, then **Run anyway**.

New to the genre? Start with **TUTORIAL** > **BASICS** in the main menu; it takes nothing for granted. The other tutorials there show how each faction and the creatures work. **HOW TO PLAY** has the basics, every key and all the words of the game on three pages. Full screen, window size, sound and the speed of the view are under **SETTINGS**.

## Run it from source

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Godot 4.8, .NET edition](https://godotengine.org/download).

1. Download or clone this repository.
2. Open `godot/project.godot` in Godot and wait until it has imported the pictures and sounds.
3. Press `F5`.

## Controls

| Key | Does |
|---|---|
| Left click | Select. Twice: everybody of that kind on the screen |
| Left button held and dragged | Select everybody in the box |
| Right click | Move, attack, harvest, board, follow |
| Mouse wheel held and dragged | Move the view, handy in a window. So do the arrow keys, the edge of the screen and a click on the minimap |
| Mouse wheel turned | Zoom |
| `A` + click | Attack everything on the way |
| `P` + two clicks | Patrol between the two points |
| `B` / `V` | Basic / advanced buildings (with a worker selected) |
| `Ctrl` + number, number | Set a group, pick it. Each group has a picture above the minimap that can be clicked too |
| `Space` | Jump to the last alarm, or to your base when all is quiet |
| `Backspace` | Back to your base |
| `Shift` | Queue orders |
| `F1` / `F2` | The list of creatures / call the tentacles, once you have them |
| `F5` / `F10` | Quick save / pause |
| `Enter` | Write to the others, in a match with friends |
| `F11` | Full screen on and off |

Everything else is on the command card at the lower right. Point at a button to see what it does, what it costs and which key it has.

## For developers

The rules live in `src/Game.Sim`, plain C# without the engine and without floating point, so the same orders always give the same match. That is what makes replays work, and matches with others: `src/Game.Net` sends only orders over the network, and every computer works out the match by itself. Godot only draws the picture and takes the input.

The sprites are rendered from small 3D models written in code, and the sounds are synthesised by a script; both are in `art-src`. All numbers are in `godot/data/game.json`.

```
dotnet test src/Game.Tests -c Release
```

[docs/DEV.md](docs/DEV.md) describes the project in detail: the folders, the tools, and the full tables of units, buildings, spells and upgrades next to their Brood War counterparts.

## Fan work

Mascot Mayhem is an unofficial, free fan game. It is not made, endorsed or sponsored by COVER Corp. hololive production, its talents, mascots, names and logos belong to COVER Corp. *StarCraft* belongs to Blizzard Entertainment; this game uses none of its art, sound or code.
