# Mascot Mayhem: technical notes and tables

For an introduction to the game see [README.md](../README.md). There are three factions, **Advent**, **Justice** and **Promise**; their rules and numbers follow Brood War. All paths below start at the root of the project. `ref images` and `Tools` exist only on the machine the game is made on, not on GitHub.

## Structure

- `src/Game.Sim`: all rules of the game, plain C# without Godot and without floating point. The same seed and the same orders give the same result on every machine, on which replays and matches with others rely.
- `src/Game.Net`: playing in a network, plain C# without Godot, see Matches with others below. `Wire.cs`: the messages. `Link.cs`: a connection. `Room.cs`: the seats before a match. `LanHost.cs`: the table and the clock. `LanClient.cs`: one player at it. `Finder.cs`: finds open games.
- `src/Game.Tests`: tests of the rules and, in `LanTests.cs`, of the network.
- `src/Game.Bench`: measures speed and balance.
- `godot`: picture, controls, interface. Open `godot/project.godot` with Godot 4.8 .NET.
- `godot/data/game.json`: the numbers of units, buildings, abilities (`abilities`) and upgrades (`upgrades`), taken from Brood War. `Milli` = thousandths, 24 `Ticks` = 1 second (one tick is one frame of Brood War at its fastest speed), 1 cell = 1 tile of Brood War, `supplyHalves` = half supply. Sight is the one exception: `sight` is the number of Brood War, and `extraSight` at the top of the file (now 2) is added for every unit and building, because the camera shows more than in Brood War.
- `godot/art/units`: the pixel pictures of the units in 8 directions, with frames for standing, walking (or flying), aiming and striking, and small pictures for the console (`_icon`, `_small`). `art-src/unit-models` makes these files, so do not edit them by hand.
- `godot/art/buildings`: the pictures of buildings and resources, also made by `art-src/unit-models`: the frames of a loop, then 3 frames of construction.
- `art-src/unit-models`: the 3D models. Units are in `Mascots.cs` (after the reference pictures), `MascotVariants.cs` (variants), `PromiseMascots.cs` and `PromiseMascots2.cs` (Promise); buildings in `Buildings.cs`, `TechBuildings.cs` and `PromiseBuildings.cs`. Change them, then run the command below. `Render.cs` turns 3D into pixels.
- `art-src/unit-models/Pets.cs`, `Pets2.cs`, `Pets3.cs`: the sixteen pets, after the pictures in `ref images/mascots/mythical creature`: five giants (the pets of Myth, whose fans have no faction) and eleven small ones. `PetHelpers.cs`: what their skills need besides (bubble, lost soul, arms, egg, Bloop without its bubble). The arms of Takodachi always come out of a gate into the void that hangs in the air (`VoidGate`), never out of the ground: when it strikes, one gate opens under the target, the arms rise out of it and its halo shines white (`Kind.Veil`: the void in that gate is see-through, so that the target stays visible); every arm of its skills and of its gift has a gate of its own. `PetSheets.cs` draws them: 8 directions, 4 frames at rest, 6 moving, 5 attacking. `Shape.Bubbles` are see-through and laid over the finished picture (Bloop). A pet that shoots (Geow, Bloop) has `muzzle` in its JSON file: where the shot leaves, for each direction. Open `pet-preview/index.html` in a browser to see them move.
- `src/Game.Sim/Sim.Pets.cs`: the rules for pets, `Sim.Skills.cs`: the skills of the giants, see Creatures below. `SimpleAi.Pets.cs` and `SimpleAi.Skills.cs`: how the computer hunts them and gets out of the way. The numbers are under `pets` in `game.json`.
- `godot/scripts/PetView.cs`: pets, gift boxes and what a gift looks like on units. `SkillView.cs`: the signs on the ground (`shaders/spread.gdshader` draws them) and what a skill does to the picture. `PetBoard.cs`: the list behind `F1`. `PetTest.cs`: their part of the self-test. `godot/art/pets`: their pictures.
- `godot/art/env`: pixel art of the landscape, drawn by `python art-src/make_environment_art.py`. Change colours or shapes in that file and run it again.
- `godot/art/ui`: the pixel font, frames of buttons and panels, drawn by `python art-src/ui/make_ui.py`. `art-src/logos` draws the title of the game (`logo.png`, in `Title.cs`) and the logos of the factions (`logo_advent.png` and so on, in `Factions.cs`), the latter after the pictures in `ref images/faction title logo`.
- `godot/art/hud`: icons of orders and abilities and the two posts of the console, drawn from the models in `art-src/unit-models/HudArt.cs` (id `hud`). The frames and slots of each faction are in `godot/art/ui`, drawn by `make_ui.py`.
- `godot/art/fx`: shots and strikes of each mascot, drawn by `python art-src/fx/make_shots.py`. Every picture is a grid of letters in that file. Who shoots what: see `ShootEffect` in `WorldView.cs`.
- `godot/icon.png` and `godot/icon.ico`: the icon of the game, a Pebble drawn from its model by `art-src/unit-models/IconArt.cs` (id `icon`), each size on its own grid.
- `godot/shaders`: how the pictures are drawn. Colours are reckoned as light: wrap every picture that is read in `light_of()` and every result in `shown()` (`colors.gdshaderinc`). Vulkan and Direct3D 12 would look right without it, but not OpenGL, which Godot falls back to on old graphics cards. After a change, compare the two with the pictures described below.
- `godot/art/sfx`: sound effects, synthesised by `python art-src/sfx/make_sfx.py` without any samples. Every sound is a short function in that file.
- `godot/scripts/Sound.cs`: decides when to play which sound.
- `godot/scripts/Console.cs`: the console at the bottom of the screen: minimap, pictures of the groups, portrait of the selected unit, 9 buttons, tooltips. `PlayerControl.cs` decides which button holds which order.
- `godot/scripts/Words.cs`: the words of the game that somebody new cannot know, what they mean and how to find them in a text. A word added there turns up in the tooltips, the tutorial and the WORDS page by itself.
- `src/Game.Sim/Sim.Promise.cs`: what only Promise has: shields, the power field of the Hope Crystal, two units that become one, the buns and pups that units make themselves, and the abilities of the faction.
- `src/Game.Sim/Sim.Moving.cs`: buildings that fly, buildings that burn and tunnels. `SimpleAi.Moving.cs`: how the computer uses them.
- `src/Game.Sim/Match.cs`, `MatchFile.cs`, `Snapshot.cs`: a match with its record of orders, the files of saved games and replays, and how the whole state of a match is packed. `godot/scripts/Archive.cs`, `ArchivePage.cs`, `ReplayBar.cs`: storing the files, the page that lists them, the time line of a replay.
- `godot/scripts/Menu.cs`, `Ui.cs`, `Backdrop.cs`: the main menu, the building blocks of the pixel interface, and the battle behind the menu. `Ui.Keys("Ctrl + 1")` and `Ui.Keys("A then @left")` make pictures of keys and of the mouse.
- `godot/scripts/Settings.cs`: what the player can set, the page for it and the file it is kept in. `Score.cs`: the table at the end of a match; the numbers are counted in `Player.Done` (`Tally` in `src/Game.Sim/Entity.cs`). `Tutorial.cs`: the tasks of the tutorial, each with its text, what the arrow points at and when it is done.
- `godot/scripts/Speech.cs`: the Vietnamese translation, from `godot/data/vi.json`. `SpeechTest.cs`: its part of the self-test. See Languages below.
- `godot/scripts/Journal.cs`: the log of each run, see Log below. `Storm.cs`: random matches with random clicks and keys, to find errors of the picture and the console. `src/Game.Bench/Storm.cs` does the same for the rules alone, and `Monkey.cs` is the senseless player of both.
- `godot/scripts/Lan.cs`: where the network meets the game. `LanPage.cs`: the list of open games and the room. `HudLan.cs`: names, chat, pause and the menu during a match with others. `LanTest.cs`: the test with two games, and random matches over the network.
- `src/Game.Sim/MapData.cs`: the layout of the maps (`CreateLadder` is Duet, then `CreateQuartet` and `CreateGrandLive`): levels of ground, ramps, mines, lakes, groves. Only one corner is drawn, the rest follows by symmetry.
- `godot/scripts/WorldView.cs`: everything on the map: units, buildings, shots, fog. `Audit.cs`: looks for flaws in the animation of units, see the commands below.
- `godot/scripts/Terrain.cs`: builds the 3D landscape from a map and scatters the plants. It is only for the eye and does not touch the rules.

## Useful commands

```
dotnet test src/Game.Tests -c Release
dotnet run -c Release --project src/Game.Bench -- perf
dotnet run -c Release --project src/Game.Bench -- duel
dotnet run -c Release --project src/Game.Bench -- ai 60                    # 60 matches of computer players; two factions can follow
dotnet run -c Release --project src/Game.Bench -- watch 1                  # tells the story of one of them: buildings and units minute by minute
dotnet run -c Release --project src/Game.Bench -- pets                     # how long small pets and giants last against armies of one kind, and what that costs
dotnet run -c Release --project src/Game.Bench -- giants 240               # does the first giant decide a match? Add "plain" to see the same matches with gifts that do nothing
dotnet run -c Release --project src/Game.Bench -- bosses                   # how often an army beats each giant, and what that costs. "plain" without skills, "hit=12 skill=exam:50" with other numbers
dotnet run -c Release --project src/Game.Bench -- save                     # time and size of saving a match
dotnet run -c Release --project src/Game.Bench -- levels                   # every level of the computer against the one below, same faction
dotnet run -c Release --project src/Game.Bench -- map quartet              # prints the layout of a map (duet, quartet, grandlive, encore)
dotnet run -c Release --project src/Game.Bench -- melee grandlive teams 2 200   # many computer players: teams or alone, matches, most seconds of computing for each
```

This looks for whatever brings a match down. The first line: matches of every kind for 55 seconds on 4 threads, some with a player who gives senseless orders to all kinds of units. The second: only computer players, everybody alone, 60 minutes each. An error is printed with its seed, and so is a tick that never ends. Run both after every change of the rules or of the computer player, with a new first seed (the third number):

```
dotnet run -c Release --project src/Game.Bench -- storm 55 4 1 45
dotnet run -c Release --project src/Game.Bench -- storm 55 4 1 60 plain
```

This draws units, buildings and resources from the 3D models again (a few minutes). Open Godot afterwards so that it imports them. Add `--sheet=preview.png` for one picture with everything:

```
dotnet run -c Release --project art-src/unit-models -- godot/art
```

Add ids at the end (such as `-- preview grem_mech --sheet=preview.png`) to draw only a few pictures into another folder.

This draws the sheets of the pets into `temp-folder/pets` (about 3 minutes; add ids for only a few, `--draft` for a quick look on grass). Copy them into `pet-preview/sheets` for the preview page:

```
dotnet run -c Release --project art-src/unit-models -- temp-folder --pets
```

This draws the title and the faction logos again (run the first line only when the reference pictures have changed):

```
godot_console --headless --script art-src/logos/to_png.gd -- "ref images/faction title logo" temp-folder
dotnet run -c Release --project art-src/logos -- temp-folder godot/art godot/art/ui
```

In the folder `godot`, after `dotnet build` (`godot_console` is the console version of Godot 4.8 .NET):

```
godot_console --headless --path . -- --selftest                    # plays by itself with pretended mouse and keys
godot_console --headless --path . -- --selftest --faction=2        # the same for what only Promise has
godot_console --headless --path . -- --selftest --tutorial         # the settings, the whole tutorial and the table at the end
godot_console --headless --path . -- --selftest --pets             # waking, beating and robbing pets, the list and every gift
godot_console --path . -- --selftest --window                      # full screen and window sizes; needs a real window
godot_console --headless --path . -- --storm=100 --seed=1          # random matches with random clicks and keys for 100 seconds, to find errors
godot_console --path . -- --shot=picture.png --ticks=10 --parade=pets --gifts --zoom=0   # all pets of a match, with gifts for both sides
godot_console --path . --fixed-fps 30 -- --shot=picture.png --ticks=10 --parade=petfight --film=40 --focus=66,60   # every pet strikes at somebody
godot_console --path . --fixed-fps 30 -- --shot=picture.png --ticks=10 --parade=skill --boss=bloop --which=0 --film=121 --every=10 --focus=64,60 --zoom=-1 --pets   # one skill of a giant, every tenth frame
godot_console --path . -- --stress                                 # frame rate with 800 units
godot_console --path . -- --stress --full=8 --after=20             # the same on Encore, 8 players with 1000 supply each, 20 seconds later. Measure the exported game: this one runs its own scripts without optimization
dotnet run --project ../src/Game.Bench -c Release -- hash          # a number for everything that happens in 5 matches. Has to stay the same when the rules only get faster
godot_console --path . -- --stress --map=grandlive --ticks=14000   # frame rate in the middle of a match of 8 computer players
godot_console --path . -- --shot=picture.png --map=quartet --players=4 --teams --play --ticks=3000   # picture of a match on another map
godot_console --path . -- --shot=picture.png --faction=2 --versus=0 --ticks=9000 --fight=26          # picture of a battle, as soon as 26 units are fighting
godot_console --path . -- --shot=picture.png --tutorial=6 --select=otomo_worker --build              # picture of a task of the tutorial
godot_console --path . -- --shot=picture.png --faction=0 --play --ticks=300 --groups=ruffian*6+jailbird*1,pebble*8 --hover=2    # groups 1 and 2, and the mouse on the third button
godot_console --path . --fixed-fps 30 -- --shot=picture.png --ticks=10 --parade=shots --film=28 --zoom=1 --focus=62,58   # frame by frame while everybody shoots
godot_console --path . -- --shot=picture.png --faction=1 --play --ticks=10 --parade=moving --focus=63,53 --wait=30       # flying and burning buildings and a tunnel
godot_console --path . -- --shot=picture.png --ticks=10 --parade=slopes --zoom=0                        # scan, storm and other rings on the ground, on ramps
godot_console --path . --rendering-driver opengl3 --rendering-method gl_compatibility -- --shot=picture.png --ticks=9000   # the same picture as on an old graphics card
godot_console --headless --path . --fixed-fps 60 -- --audit=14000 --faction=2 --versus=1   # half a minute: counts units that slide, waver, look the wrong way
```

The five self-tests do not get in each other's way and can run at the same time.

Matches with others need two games. Start both lines at about the same time, each in a console of its own; what one does, the other waits for. The second pair plays random matches, ten times as fast as life, with more guests if `--guests` says so (each needs a seed of its own):

```
godot_console --headless --path . -- --selftest --lan=host
godot_console --headless --path . -- --selftest --lan=join

godot_console --headless --path . -- --storm=60 --lan=host --seed=1 --guests=1
godot_console --headless --path . -- --storm=60 --lan=join --seed=100
```

`--menu=settings --drop` with `--shot` makes a picture of the open list of languages. `--menu=lan` and `--menu=room` with `--shot` make pictures of the two pages, `--lan` and `--lan=menu` of a match with a pause.

## Version

The number is `config/version` in `godot/project.godot`; the main menu shows it as EARLY ACCESS. The game stays in Early Access until it is ready to be called version 1.

## Matches with others

- **The idea**: every computer works out the whole match by itself, and only orders travel (lockstep). A match of 8 with 1000 units needs no more than a match of 2 with 10: a few kilobytes a second for each player.
- **The lobby** shows only who is there. The host adds computer players one by one (`LanHost.Add`) and takes them away with the X; everybody behind a free seat moves up. Whoever comes in, person or computer, joins the team with fewer players (`Room.NextTeam`), and a new computer player is as strong as the one before it.
- **The host** is the clock. Orders of all players go to it, and 24 times a second it sends one packet to everybody: the number of the tick and all orders that belong to it. A game may only work out a tick when its packet is there. An order therefore takes one way to the host and back, one or two ticks in a home network. The host's own player is treated like everybody else (`Pipe`).
- **Slow computers**: every player reports how far it is. When somebody is more than 14 ticks behind, the clock goes slower; from 40 ticks on it waits and says for whom, for at most 45 seconds.
- **Leaving**: the host puts a `Leave` order into the match, so all computers replace the player in the same tick. In a duel the match is lost, otherwise a computer player (Normal) takes over. When the host is gone, every other game goes on by itself with computer players for all the others.
- **Out of sync**: once a second all computers report a number for the state of their match (`Sim.Hash`). If two of them differ, the match ends, the replay is kept, and each computer writes `out of sync ... .txt` with the state of the last seconds into its log folder. Compare the files of two players: the first line that differs shows where to look.
- **Finding games**: the page asks the whole network once a second (UDP broadcast), and hosts answer to the one who asked. Connections are TCP. Both use the first free port from 47700 to 47704 on the computer of the host; nobody else needs a hole in the firewall.
- **Firewall**: Windows asks at the first HOST GAME, once for each place the game is started from. After a wrong answer it never asks again; the rule can be changed under "Allow an app through Windows Firewall". It has to cover the kind of the network (`Get-NetConnectionProfile`), and Windows takes many networks at home for public.
- **Same rules**: a game can only be joined with the same rules number, which is also in saved games and replays, and the same `Wire.Protocol`. Raise `Protocol` when a message changes.
- **What comes in is not trusted**: every message has a limit for its length and for each list in it, the player of an order is set by the host, and the rules check every order as they do for the player at this computer. Whoever sends nonsense is sent away.
- **Names** have no accents, because the pixel font has none; they are taken off while somebody types. The field is empty until the player enters a name; without one the host calls them Player, Player 2 and so on. The name of the Windows user is never used, because it might be the real one.

## Texts

All texts in the code and in `game.json` are English and follow these rules. Vietnamese is a translation on top, see [Languages](#languages). Names and descriptions are in `game.json` (`name`, `tip`, for the skills of giants also `counter`), everything else stands where it is shown.

- **Voice**: that of the interface of a strategy game: short, direct, with the words of the genre, no jokes and no cheering. The mascots are in the names and in what units do ("Slow baker. Its Fresh Buns run to ground units ..."), not in the grammar of messages.
- **Say what the player needs**: numbers instead of "more" or "farther", and the time a thing lasts. The numbers in `tip` are written by hand: change them together with the values next to them.
- **Forms**: an upgrade says what it adds ("+2 sight for Brat Pilots") or what somebody learns ("Pages learn Sticky Ink: slows units ..."). An ability says what it does ("Drains ..."). A unit says what it is for, and what it cannot do. Tooltips and labels have no full stop at the end, messages of several sentences and the tutorial do.
- **One name for each thing**: select (units), target (for an ability), minimap, camera, control group or group number, rally point, ground units and air units, friendly units, main building, cost, refund, lobby, host, build (version). Stunned, hidden, burrowed, cloaked. Familiar and Myth, always with a capital letter, and creatures for both, never "pet" or "giant". Creatures are beaten, buildings destroyed, units fall. Myths have skills, units have abilities.
- **Words with a box** (`Words.cs`) are found by their spelling: Splash with a capital letter, "needs power", "no power", "gives power", Lookout, Hidden, Familiar, Myth.
- **Never** names of StarCraft, and not the two damage types of Brood War: a weapon says "Best against large units".
- Tests quote some texts: look for the old one in `SelfTest.cs`, `PetTest.cs`, `LanTest.cs` and `LanTests.cs` when you change it. A change in `game.json`, even of a text, changes the number of the rules, so older saved games and replays cannot be opened and players in a network need the same build.

## Languages

LANGUAGE in SETTINGS: English, which is the default, or Vietnamese. It belongs to the player, not to the match: in a network each player has their own, and it touches neither the rules nor saved games.

- `godot/data/vi.json` holds the English text and its Vietnamese one. `{0}`, `{1}` stand for what the game fills in, `*...*` for coloured words, and both must be there on both sides. Edit the file by hand.
- `Speech.In(text)` looks a text up: first the whole text, then the entries with `{0}`, then its parts at line breaks, double spaces and the first colon. What is not in the file stays English. Labels and buttons are translated on their own, so their `.Text` stays English; texts that the game draws or breaks into lines itself go through `Speech.In` or `Ui.Broken`.
- **Names are translated too**: units, buildings, upgrades, abilities, gifts and skills each have an entry in `vi.json`, written with a capital at the start of every word. The same in both languages: mascots (Otomo, Ruffian, Pebble, ...), creatures, resources, factions and groups, and the words Familiar and Myth. So *Otomo Rifleman* is *Otomo Súng Trường*. A new unit or upgrade needs such an entry; the self-test names every text with an English name left in it. What people write in the chat is never translated (`Ui.BrokenRaw`).
- **Colours in tooltips** (`Words.Marks`), in both languages: units green, buildings orange, upgrades and abilities violet, words that can be explained light blue.
- **Words**: supply *dân số*, Lookout *trinh sát*, hidden *tàng hình*, burrowed *ẩn dưới đất*, shield *khiên*, armor *giáp*, energy *năng lượng*, Splash *sát thương lan*, power *điện*, add-on *nhà phụ*, rally point *điểm tập kết*, worker *công nhân*, caster *quân dùng chiêu*, creature *sinh vật*, match *trận*, host *chủ phòng*, hatchling *ấu trùng*, Gloom *Vùng Tối*.
- The letters are in `pixel_font_vi.png`, drawn by `art-src/ui/make_ui.py`. They are two pixels higher than the English ones, so a text has to fit with fewer lines.
- `--lang=vi` or `--lang=en` starts the game in that language without changing the setting. `--missing=file` writes down every text that has no translation: run the self-tests with both after a change of texts. `SpeechTest.cs` also goes through texts that are rarely seen.

## Settings

SETTINGS in the main menu or while paused. Every change works at once and is kept in `settings.cfg`, next to the saved games.

- **Language**: English or Vietnamese, see [Languages](#languages). A list that opens with a click (`DropDown.cs`); it always uses the font with Vietnamese marks.
- **Sound**: off, 25, 50, 75 or 100.
- **Screen**: full screen, or a window of a size that fits on the screen. `F11` or `Alt` + `Enter` switches between the two at any time. In full screen the mouse cannot leave the game, so that the edges work with a second monitor too.
- **Camera speed**: how fast the arrow keys and the edges move the camera.
- **Edge scroll**: whether the mouse moves the camera at the edge of the screen. In a window it is easier to hold the mouse wheel down and drag.
- **Keyword tips**: whether tooltips come with boxes that explain the words in them.

## Tutorial

TUTORIAL in the main menu opens a list of five lessons in three parts, in any order: BASICS, FACTIONS (ADVENT, JUSTICE and PROMISE) and CREATURES. A finished one has a tick (`tutorial/done` in the settings, one bit for each).

**BASICS** is a match on Duet as Justice against an opponent that only builds an Abyss Cave and four Ruffians. A panel gives 18 tasks, one after another, and an arrow points at the right place, for an attack together with a red circle on the minimap; SKIP goes on without doing it, and BACK shows the task before once more: if that is done already, it stays until NEXT. A task is done when everything on its list is; dim rows without a tick are only hints. The keys are pictures, and the text beside them says what they do, not what to press. A building that its worker has left gets a small box of its own at the right edge and an orange arrow, in every task. The first six are for people who have never played such a game: what it is about, moving the view, the minimap, left click, right click, several units at once. Every task has a list of what to press, with pictures of the keys and the mouse, and ticks off what has been done. Coloured words show what they mean when the mouse is on them. It follows the faction data, so names, prices and keys in the text are always those of the game. It can be saved and loaded like any match and goes on at the same task.

**The other four** (`Lessons.cs`, `LessonSteps.cs`) are for people who know the basics. They begin with a base that stands already and plenty of resources, and nobody attacks it by itself. Buildings, units and upgrades are finished 3 times as fast as in a match.

- **Economy and buildings** are shown row by row, as in BASICS.
- **Units are taught by trials** (`Trials.cs`): two sentences about what a unit can do, units to use, a real situation and a goal. Any way that reaches the goal counts. The enemy waits until the player gives the first order, or for one minute. Whoever loses gets new units after 4 seconds and a hint. The hint also comes after 45 seconds without progress, or with the button HINT. Afterwards one sentence says why it worked. It stays for 4 seconds; NEXT is faster. Until they have been selected, the units that a trial is about have arrows over them (`Trial.About`, one kind after the other). A group of more than 6 has one arrow over its middle.
- **Abilities are taught by practice** (`Practice` in `Lessons.cs`) where a fight would only distract: the targets stand still, nobody is hurt by attacks, and energy comes back at once. Each `Drill` names an ability, who uses it and on whom. All targets have to be in sight from the start. A practice goes on 3 seconds after the last ability, or later if its `last` row waits for an effect.
- **Tasks can follow each other on the same map.** A trial with `Join` goes on with what the task before has left, if that one has just been done, and only changes what it has to. `Calm` keeps anything from being decided while the player reads, and `Rush` starts the trial at once. Whoever loses, goes back or loads a saved game gets the whole situation from `Set`. The tasks about Bloop work like this.
- Nobody may begin a task behind a cliff or a tree: the self-test asks `WorldView.Covered` for everybody in a trial.
- Every trial can be won in the way of its hint, and nearly all are lost by just attacking. `Trials.cs` does not need Godot, so a small console program can try out other numbers.
- A lesson that was saved begins its current task again. Lessons leave no replays, because they put units on the map that no order has made.
- CREATURES: they come only when a task needs them, and its Bloop has 3000 health instead of 5000.
- Self-tests: `-- --selftest --tutorial --course=1` (Advent), `2` (Justice), `3` (Promise), `4` (pets). They press only what the rows say and click where the arrow points.

## End of a match

The table counts for every player:

- **Units** made, lost and killed. The units everybody starts with do not count as made. Mines, Fresh Buns, Sanallite Pups, the copies of Mirror Image and Living Pages do not count at all.
- **Buildings** built, lost and razed. Cancelled buildings do not count.
- **Gathered**: what workers brought home, not what is left.

A kill belongs to the player who did the last damage, also when it was a spell or a fire that finished the job. Hitting your own side is a loss, but nobody's kill.

## Saved games and replays

- **Automatic**: every 3 minutes, and when a match is left for the menu, for another match or by closing the game. The last 3 are kept.
- **By hand**: `F5` for a quick save (one slot, each save replaces the one before), or `Esc` > SAVE GAME to give it a name.
- **Loading**: LOAD in the main menu, or `Esc` > LOAD GAME. The match goes on exactly where it was saved, with groups, camera and everything explored.
- **Replays**: every match of at least 20 seconds is recorded, those between computer players too. The last 50 are kept. Watch them under REPLAYS in the main menu, or with WATCH REPLAY right after a match.
- In a replay: click on the time line to jump to any moment, choose 1X to 8X, press `Space` to hold or go on. The whole map and everybody's resources are visible.
- The files are in `%APPDATA%\Godot\app_userdata\Mascot Mayhem- Pet Party`, folders `saves` and `replays` (the button OPEN FOLDER goes there). The folder has the former name of this version, so that nobody loses anything and version 0.9 keeps its own; `custom_user_dir_name` in `project.godot` says which one it is.
- Saved games and replays work only with the version of the game that made them. After any change of `game.json` or of a file in `src/Game.Sim`, older ones are still listed but cannot be opened.

## Creatures

The small ones are called **Familiars** in the game, the giant ones **Myths**, all together creatures. In the code, in `game.json` and in the options of the commands they are still pets, small and giant.

- **Who comes**: every match draws 4 of the 11 Familiars (2 that suit the beginning, 2 of the later ones) and 3 of the 5 Myths. Familiars: the first at 3:00, then every 3 minutes, the same creature at the mirrored place for everybody, 600 health. Myths: the first at 7:00, the next 4 minutes after the last was beaten, announced 40 seconds before, 5000 health.
- **Fighting**: they sleep until they are attacked, and only on an explicit order. They strike back at that side alone, follow for at most 8 cells, then go back to sleep and heal. One blow takes at most 100 health, so that a single shot of a big gun does not end it. Geow (a laser) and Bloop (waves) reach 4 cells, all the others have to come close.
- **Skills of the Myths**: one about every 9 seconds, never the same twice in a row, and always with a sign on the ground 1 to 2 seconds before. They touch only the sides that attack the Myth. The fourth comes once, below 40 % health (the egg of Kotori when its health is gone). A strong blow of the Myth itself does 10 damage.
- **The box** stays for 60 seconds. The first side to touch it has the gift, a Myth's box opens after 3 seconds of standing there alone. In teams everybody has it.
- **Gifts** are percentages and count for units, not for buildings (Nemu also mends buildings). Lasting ones count once. Everybody sees who has what.

| Creature | Gift | What it does |
|---|---|---|
| Mr. Squeaks | Secret Stash | 200 Penlight at once |
| Boros | Shed Skin | all units get back 40 % of their health and shield at once |
| Geow | Crystal Coat | 90 s: a crystal takes damage worth 15 % of a unit's health |
| Hootsie | Night Owl | 90 s: units see 3 farther and find everything that hides |
| Bloom & Gloom | Double Shift | 90 s: units are ready 25 % faster |
| Nemu | Sweet Dreams | 90 s: units and buildings heal 1 % a second |
| Pero (late) | Little Bites | 90 s: units heal by 15 % of the damage they do |
| Popo (late) | Wrecking Beak | 90 s: 30 % more damage to buildings |
| Immergold (late) | Golden Tune | 50 energy at once, 90 s: research is 50 % faster |
| Shadow (late) | Long Night | 90 s: enemies see 3 less far |
| Yorick (late) | Needle Coat | 90 s: 15 % of the damage goes back |
| **Bloop** | Big Bite | 4 % more damage for the rest of the match |
| **Bubba** | Zoomies | 6 % faster for the rest of the match |
| **Kotori** | Rebirth | 1 min: a unit that falls comes back once at the main base with half its health |
| **Takodachi** | Call of the Ancient One | once: tentacles for 20 s, in sight of one's own side and away from buildings |
| **Death-sensei** | Last Lesson | 2 min: enemies below 8 % health fall at once |

| Myth | Skill | What it does | What helps |
|---|---|---|---|
| **Bloop** | Tidal Wave | a wave 3 cells wide rolls 8 cells ahead: 25 damage, carries units back | step out of its lane |
| | Bubble Trap | 3 units float for 3 s: they cannot fight, nothing hurts them | leave the circles, shoot the bubbles (60 health) |
| | Whirlpool | 4 cells around, pulls ground units in for 3 s, then 30 damage | leave the ring early |
| | Pop! (last) | 30 damage 4 cells around, then 5 s without a bubble: takes 30 % more | step back, then strike |
| **Bubba** | Fetch! | runs 8 cells ahead and back: 20 damage, 1 s of stars | leave the lane |
| | Big Bark | units in front of it run away for 1.5 s | stand behind it |
| | Dig | comes up after 3 s where most units are: 30 damage | spread out when the dust comes closer |
| | Good Boy (last) | chews a bone for 3 s and gets back 10 % | 300 damage make it drop the bone |
| **Kotori** | Fire Breath | the ground in front burns for 4 s, 6 damage a second | go around |
| | Feather Rain | 6 feathers, 20 damage each | spread out, leave the circles |
| | Updraft | blows units away and flies for 4 s | units that shoot at flyers |
| | Phoenix Egg (last) | out of health it is an egg (600 health) for 8 s, then back with 25 % | break the egg |
| **Takodachi** | Grasping Arms | holds 3 units for 2.5 s, 4 damage a second | leave the circles, cut the arms (80 health) |
| | Ink Fog | 6 s: units inside shoot only 2 cells far | step out |
| | Ring of Arms | keeps ground units in for 5 s | cut down one arm; flyers pass |
| | Ancient Call (last) | sleeps, unhurt, while 4 big arms fight for it, at most 6 s | cut down all four: it sees stars for 3 s |
| **Death-sensei** | Reaper's Sweep | the half circle in front, 5 cells: 25 damage | get behind it |
| | Deadline | the 3 most expensive units lose 40 % of their health after 6 s | 6 cells away from it |
| | Lost Souls | up to 6 units that fell here rise for 10 s | hit many at once |
| | Final Exam (last) | 40 damage within 6 cells except in 2 bright circles, 2 s of warning | run into the light |

How much the first Myth decides, in 236 matches of equal factions: whoever takes it wins 67 of 100. With gifts that do nothing it is 56, because the stronger side gets there first anyway.

## Log

Every run of the game writes a text file `logs\game <date> <time>.log` next to the saved games; LOG FOLDER in SETTINGS goes there. The newest 10 are kept.

- **At the start**: version, Windows, processor, graphics card and driver, window.
- **Matches**: map, factions, levels, teams and seed, every save, the end, and a line for every minute: pictures a second, time for the rules, memory, units and buildings of each player.
- **Errors** of the scripts and of the engine, with the way they took. The same one is written only a few times.
- **Crashes**: what .NET has to say when nothing can be saved any more, such as a stack overflow. In exported games on Windows only.
- **Standstill**: when the game has not moved for 10 seconds, and what it was busy with.

A run that ends the way it should has the line "Closed normally". If it is missing, the main menu says so at the next start and leads to the file. When an error happens in the rules, the match stops and is not saved any more, so the automatic saves from before stay good.

To see what the log keeps, start an exported game with `-- --crash=overflow` (or `error`, `thread`, `tick`, `still`).

A crash can often be repeated from the last automatic save, because it goes on with the same computer players and the same dice: `-- --load=C:/folder/auto3.save`.

## Maps

Chosen on the first page of PLAY (and of WATCH AI VS AI).

| Map | Players | Size (cells) | Bases | What it is like |
|---|---|---|---|---|
| Duet | 2 | 128x128 | 10 | Ladder map for 1v1 with three lanes of attack |
| Quartet | 4 | 192x192 | 20 | A corner for each and a hill in the middle with ramps on all four sides |
| Grand Live | 8 | 256x256 | 28 | After the idea of The Hunters: 4 corners and 4 edges, and always a base to fight over between two neighbours |
| Encore | 8 | 256x256 | 28 | Like Grand Live, but every Penlight patch and every spring holds 50,000 (after the idea of Big Game Hunters), and the supply limit is 1000 for everybody instead of 200 (`MapData.MaxSupplyHalves`) |

Every map has 3 levels of ground: the main base is on the highest, the natural expansion on the middle one, the centre on the lowest. Ramps are the only way up or down, and nobody sees up from below.

On the larger maps 2, 4, 6 or all places can be filled, under one of two rules:

- **Free for all**: everybody against everybody.
- **Two teams**: half against half. Allies start next to each other, share what they see, heal and help each other, and cannot hit each other. The whole team wins or loses.

Starting places are random in every match. You are always blue; everybody else has a colour of their own, shown at the upper right. Whoever has lost all buildings is out, and their units disappear. If you are out first, KEEP WATCHING lets you see the end.

## Computer opponents

The factions of the computer players (Advent, Justice, Promise or random) and their level are chosen after the map. Where there are several, each has a button in the colour it will have in the match: a click goes on to the next faction, a right click back. ALL OPPONENTS gives all opponents the same one and leaves allies alone. In `Setup`, `Others` holds the faction for each player by number. When two players have the same faction, units and buildings get an outline in the colour of their owner.

- **Easy**: few workers and no abilities. From minute 5 on, one or two of its cheapest units come every two minutes, fight for 7 seconds and go home. The first real attack comes after minute 15 with 6 supply, every later one is 3 supply larger (18 at most) and at least 4 minutes later, and its army is never larger than that. Its units are as strong as everybody else's, so what a beginner learns about them stays true on the other levels.
- **Normal**: slower reactions than Hard, an army of at most 45 supply, first attack after minute 7.
- **Hard**: plays as well as it can and does not cheat with resources.
- **Insane**: like Hard, with 50% more from every trip to a mine.

A computer player that has nothing left to come back with sends its workers to fight, and then gives up.

These numbers are at the top of `src/Game.Sim/SimpleAi.cs`. On every level the computer knows where the buildings of its enemies are.

## Resources

- **Penlight** (like minerals): 8 patches at every base.
- **Kirameki** (like Vespene gas): one Kirameki Spring at every base. It needs a Kirameki Well (Advent), Kirameki Pump (Justice) or Stardust Siphon (Promise) on top; 3 workers are enough for one spring. A dry spring still gives 2 for each trip.

## Tech trees

The same as in Brood War. The building it stands for is given in brackets.

**Gloom (creep):** the buildings of Advent have to stand on Gloom, except The Cell and the Kirameki Well. The Cell (and what it upgrades to), Crystal Sprout, Abyss Tentacle and Eye Tower spread it 10 cells to each side and about 6 cells up and down, one cell for each source every 16 ticks. Without a source the Gloom draws back until it is left only under buildings. Justice and Promise cannot build on it. The rules are in `src/Game.Sim/Sim.Creep.cs`.

**Advent** (Zerg). Every unit hatches at The Cell.

| Building | Needs | Unlocks |
|---|---|---|
| The Cell (Hatchery) | | Novelite, Novelite Balloon |
| Kirameki Well (Extractor) | | Kirameki |
| Abyss Cave (Spawning Pool) | The Cell | Ruffian, Grand Prison, Gem Mine, Abyss Tentacle |
| Forbidden Library (Evolution Chamber) | The Cell | Eye Tower |
| Crystal Sprout (Creep Colony) | The Cell | spreads Gloom; upgrades to Abyss Tentacle (Sunken Colony) or Eye Tower (Spore Colony) |
| Gem Mine (Hydralisk Den) | Abyss Cave | Pebble; Spiked Pebble with a Grand Prison |
| Grand Prison (Lair), upgraded from The Cell | Abyss Cave | Birdcage Tower, Page Nest |
| Birdcage Tower (Spire) | Grand Prison | Jailbird, Jailbird Chick |
| Page Nest (Queen's Nest) | Grand Prison | Page, Abyssal Prison |
| Abyssal Prison (Hive), upgraded from Grand Prison | Page Nest | Novelknight Hall, Ink Pond, Grand Birdcage |
| Grand Birdcage (Greater Spire) | Abyssal Prison | Jailbird Warden, Jailbird Storm |
| Novelknight Hall (Ultralisk Cavern) | Abyssal Prison | Novelknight |
| Ink Pond (Defiler Mound) | Abyssal Prison | Bookwyrm |
| Escape Tunnel (Nydus Canal) | Abyssal Prison | a way from one end to the other |

The worker builds the first end of an Escape Tunnel. That one digs the second end by itself, for free, anywhere on Gloom. Ground units that go in at one end come out at the other in the same moment. When one end is lost, the other can dig a new one.

**Justice** (Terran).

| Building | Needs | Unlocks |
|---|---|---|
| Hall of Justice (Command Center) | | Otomo Worker |
| Rose Garden (Supply Depot), Kirameki Pump (Refinery) | | supply, Kirameki |
| Training Ground (Barracks) | Hall of Justice | Otomo Rifleman |
| Design Office (Engineering Bay) | Hall of Justice | Firework Tower (Missile Turret) |
| Otomo Academy (Academy) | Training Ground | Otomo Flamer, Otomo Medic |
| Rose Bunker (Bunker) | Training Ground | holds 4 Otomos |
| Gremlin Workshop (Factory) | Training Ground | Grem; Rosarian with a Machine Annex (Machine Shop) |
| Armory (Armory) | Gremlin Workshop | Grem Mech, Chattini Valkyrie |
| Chattini Airfield (Starport) | Gremlin Workshop | Chattini Pilot; the other flyers with a Control Tower (Control Tower) |
| Research Institute (Science Facility) | Chattini Airfield | Chattini Scientist; add-on Physics Lab (Physics Lab) or Covert Office (Covert Ops) |
| Physics Lab | Research Institute | Chattini Battleship |
| Covert Office | Research Institute | Otomo Phantom (also needs an Otomo Academy) |

The Hall of Justice has room for one of two add-ons: Searchlight Tower (Comsat Station, needs an Otomo Academy) or Verdict Silo (Nuclear Silo, needs a Covert Office).

**Buildings that fly:** four Chattini carry the Hall of Justice (in the air: Circuit Court), Training Ground, Design Office, Gremlin Workshop, Chattini Airfield and Research Institute to another place on ropes. As in Brood War:

- Only a building without work can take off. In the air it does nothing but move, slowly, and only weapons against flyers can hit it.
- An add-on stays behind and does nothing alone. Any building of its kind that lands on its left can use it.
- A Hall of Justice cannot land too close to Penlight. A Hall that was corrupted by a Page can still fly.

**Buildings that burn:** below a third of its health a building of Justice is on fire and loses health until it is gone. Repair it above a third to put the fire out. Below two thirds it only smokes.

**Promise** (Protoss). A Sapling only calls a building and goes back to work, the building arrives by itself. All of them except World Tree, Hope Crystal and Stardust Siphon have to stand in the power field of a Hope Crystal, and stop working when that crystal is gone.

| Building | Needs | Unlocks |
|---|---|---|
| World Tree (Nexus) | | Sapling |
| Hope Crystal (Pylon), Stardust Siphon (Assimilator) | | supply and power, Kirameki |
| Hour Gate (Gateway) | World Tree | Brat |
| Chaos Forge (Forge) | World Tree | Sundial (Photon Cannon), upgrades of weapons, armor and shields |
| Halo Fountain (Shield Battery) | Hour Gate | refills shields |
| Clockwork Core (Cybernetics Core) | Hour Gate | Kronie |
| Chaos Gym (Citadel of Adun) | Clockwork Core | faster Brats |
| Twilight Chapel (Templar Archives) | Chaos Gym | IRyStocrat, Hooman |
| Star Bakery (Robotics Facility) | Clockwork Core | Sapling Lift |
| Star Mill (Robotics Support Bay) | Star Bakery | Sanallite |
| Owl Observatory (Observatory) | Star Bakery | Hooman Lookout |
| Comet Hangar (Stargate) | Clockwork Core | Brat Pilot, Brat Dicer |
| Orrery (Fleet Beacon) | Comet Hangar | Big Sanallite |
| Grand Clocktower (Arbiter Tribunal) | Comet Hangar, Twilight Chapel | Kronie Timekeeper |

## Units

Names in italics are variants that were added; the others follow `ref images/troop ref.xlsx`. The unit of Brood War that each one is modelled on is given in brackets.

| Advent | Justice | Promise |
|---|---|---|
| Novelite (Drone) | Otomo Worker (SCV) | Sapling (Probe) |
| *Novelite Balloon* (Overlord), gives supply | Otomo Rifleman (Marine) | Brat (Zealot), two swings of its sword at a time |
| Ruffian (Zergling), hatches in pairs | Otomo Flamer (Firebat) | Kronie (Dragoon) |
| Pebble (Hydralisk) | *Otomo Medic* (Medic), heals mascots on the ground by winding them up | IRyStocrat (High Templar) |
| *Spiked Pebble* (Lurker), evolves from a Pebble, hits everybody in a line | Otomo Phantom (Ghost) | Hooman (Dark Templar), always hidden |
| Jailbird (Mutalisk) | Grem (Vulture) | *Seraph IRyStocrat* (Archon), two IRyStocrats in one |
| *Jailbird Chick* (Scourge), dives into flyers and bursts | Rosarian (Siege Tank) | *Nightmare Hooman* (Dark Archon), two Hoomans in one |
| *Jailbird Warden* (Guardian), evolves from a Jailbird, long range against the ground | *Grem Mech* (Goliath) | *Sapling Lift* (Shuttle), 8 seats |
| *Jailbird Storm* (Devourer), evolves from a Jailbird, hits air | Chattini Pilot (Wraith) | Sanallite (Reaver), bakes Fresh Buns that run to the enemy |
| Page (Queen) | *Chattini Transport* (Dropship), 8 seats | *Hooman Lookout* (Observer), hidden, sees hidden units |
| Novelknight (Ultralisk) | *Chattini Valkyrie* (Valkyrie), rockets against air | *Brat Pilot* (Scout) |
| *Bookwyrm* (Defiler) | Chattini Scientist (Science Vessel) | *Brat Dicer* (Corsair) |
| | *Chattini Battleship* (Battlecruiser) | *Big Sanallite* (Carrier), raises Sanallite Pups that fly out to fight |
| | | *Kronie Timekeeper* (Arbiter), hides everybody around it |

Flyers cross cliffs, woods and buildings in a straight line and see up to high ground.

## Combat

As in Brood War there are ordinary attacks, attacks made for large targets (Explosive: 50% against small, 75% against medium units) and attacks made for small ones (Concussive: 50% against medium, 25% against large units). The game does not show these two names, it says what the attack does. "Organic" and "Mechanical" appear as Mascot and Machine, "Detector" as Lookout, "Larva" as Hatchling. `game.json` and the code keep the original names, which makes them easier to compare.

- Splash damage falls off with distance.
- A weapon with `flightTicks` does its damage when the shot lands (`Sim.Shells`, event `Impact`). The shot follows its target and lands even if the shooter is gone. Everything that is thrown has it: feathers, gears, fireballs, orbs, dice and so on, and each jump of a Jailbird's feather. Lasers, rifles, claws and blades do their damage at once. In the view `ShootEffect` lets it fly for exactly that long and `ShotLands` draws the hit.
- Shots from low ground at a target on high ground hit about half of the time.
- Units and buildings of Advent heal by themselves.
- Units and buildings of Promise have a shield as well. It takes every hit first, ignores armor and size, and fills up again by itself.
- Hidden units, burrowed units and mines can only be hit with a Lookout close by: Novelite Balloon, Eye Tower, Firework Tower, Chattini Scientist, Searchlight, Hooman Lookout, Sundial.

## Abilities

The ability of Brood War is given in brackets. Energy, range, duration and price are in `game.json`.

| Ability | Unit or building | Key | Energy | Researched at |
|---|---|---|---|---|
| Burrow (Burrow) | Novelite, Ruffian, Pebble, Bookwyrm, Corrupted Otomo | `U` |  | The Cell |
| Burrow (Burrow of the Lurker) | Spiked Pebble | `U` |  | known from the start |
| Bookmark (Parasite) | Page | `R` | 75 | known from the start |
| Living Pages (Spawn Broodlings) | Page | `T` | 150 | Page Nest |
| Sticky Ink (Ensnare) | Page | `E` | 75 | Page Nest |
| Corrupt (Infest Command Center) | Page | `I` |  | known from the start |
| Ink Cloud (Dark Swarm) | Bookwyrm | `W` | 100 | known from the start |
| Cursed Ink (Plague) | Bookwyrm | `G` | 150 | Ink Pond |
| Devour (Consume) | Bookwyrm | `C` |  | Ink Pond |
| Repair (Repair) | Otomo Worker | `R` |  | known from the start |
| Energy Drink (Stim Pack) | Otomo Rifleman, Otomo Flamer | `T` |  | Otomo Academy |
| Tune-Up (Restoration) | Otomo Medic | `R` | 50 | Otomo Academy |
| Flash Photo (Optical Flare) | Otomo Medic | `F` | 75 | Otomo Academy |
| Cloak (Personnel Cloaking) | Otomo Phantom | `C` | 25 | Covert Office |
| Impound (Lockdown) | Otomo Phantom | `L` | 100 | Covert Office |
| Final Verdict (Nuclear Strike) | Otomo Phantom | `N` |  | known from the start |
| Lay Mine (Spider Mines) | Grem | `I` |  | Machine Annex |
| Artillery Mode (Siege Mode) | Rosarian | `O` |  | Machine Annex |
| Walk Mode (Tank Mode) | Rosarian (Artillery) | `O` |  | known from the start |
| Cloak (Cloaking Field) | Chattini Pilot | `C` | 25 | Control Tower |
| Barrier (Defensive Matrix) | Chattini Scientist | `D` | 100 | known from the start |
| Power Cut (EMP Shockwave) | Chattini Scientist | `E` | 100 | Research Institute |
| Toxic Beam (Irradiate) | Chattini Scientist | `I` | 75 | Research Institute |
| Giga Cannon (Yamato Gun) | Chattini Battleship | `Y` | 150 | Physics Lab |
| Searchlight (Scanner Sweep) | Searchlight Tower | `E` | 50 | known from the start |
| Storm of Hope (Psionic Storm) | IRyStocrat | `T` | 75 | Twilight Chapel |
| Mirror Image (Hallucination) | IRyStocrat | `L` | 100 | Twilight Chapel |
| Ascend (Archon Warp) | two IRyStocrats | `R` |  | known from the start |
| Nightmare (Dark Archon Meld) | two Hoomans | `R` |  | known from the start |
| Backfire (Feedback) | Nightmare Hooman | `F` | 50 | known from the start |
| Hypnotic Stare (Mind Control) | Nightmare Hooman | `C` | 150 | Twilight Chapel |
| Bad Dream (Maelstrom) | Nightmare Hooman | `E` | 100 | Twilight Chapel |
| Bad Roll (Disruption Web) | Brat Dicer | `D` | 125 | Orrery |
| Rewind (Recall) | Kronie Timekeeper | `R` | 150 | Grand Clocktower |
| Time Stop (Stasis Field) | Kronie Timekeeper | `T` | 100 | Grand Clocktower |
| Refill (Recharge Shields) | Halo Fountain | `R` | 1 for every 2 points of shield | known from the start |

A Verdict Silo has to load a Final Verdict before an Otomo Phantom can call it down.

## Upgrades

`x3` means three levels. A building researches one thing at a time; `Esc` cancels it and returns the price.

**Advent**

| Building | Upgrades |
|---|---|
| The Cell | Burrow (Burrowing) |
| Grand Prison | Balloon Eyes (Antennae), Hot Air (Pneumatized Carapace), Balloon Baskets (Ventral Sacs) |
| Abyss Cave | Swift Paws (Metabolic Boost), Frenzy (Adrenal Glands) |
| Forbidden Library | Claws and Blades x3, Gem Power x3, Thick Skin x3 |
| Gem Mine | Rolling Stones (Muscular Augments), Focus Gem (Grooved Spines), Spike Growth (Lurker Aspect) |
| Birdcage Tower | Sharp Feathers x3, Thick Feathers x3 |
| Page Nest | Living Pages (Spawn Broodlings), Sticky Ink (Ensnare), Deep Reading (Gamete Meiosis) |
| Novelknight Hall | Charge Training (Anabolic Synthesis), Heavy Plate (Chitinous Plating) |
| Ink Pond | Cursed Ink (Plague), Devour (Consume), Bottomless Ink (Metasynaptic Node) |

**Justice**

| Building | Upgrades |
|---|---|
| Design Office | Otomo Gear x3, Otomo Uniforms x3 |
| Otomo Academy | Long Barrels (U-238 Shells), Energy Drinks (Stim Pack), Tune-Up (Restoration), Flash Photo (Optical Flare), Bigger Mainspring (Caduceus Reactor) |
| Machine Annex | Turbo Engine (Ion Thrusters), Gremlin Mines (Spider Mines), Artillery Mode (Siege Tech), Long-Range Rockets (Charon Boosters) |
| Armory | Workshop Firepower x3, Workshop Plating x3, Chattini Firepower x3, Chattini Plating x3 |
| Control Tower | Vanishing Act (Cloaking Field), Pilot Battery (Apollo Reactor) |
| Research Institute | Power Cut (EMP Shockwave), Toxic Beam (Irradiate), Scientist Battery (Titan Reactor) |
| Physics Lab | Giga Cannon (Yamato Gun), Battleship Battery (Colossus Reactor) |
| Covert Office | Impound (Lockdown), Phantom Cloak (Personnel Cloaking), Night Goggles (Ocular Implants), Phantom Battery (Moebius Reactor) |

**Promise**

| Building | Upgrades |
|---|---|
| Chaos Forge | Council Power x3 (Ground Weapons), Council Armor x3 (Ground Armor), Halo Shields x3 (Plasma Shields) |
| Clockwork Core | Comet Guns x3 (Air Weapons), Comet Plating x3 (Air Armor), Long Hands (Singularity Charge) |
| Chaos Gym | Rat Race (Leg Enhancements) |
| Twilight Chapel | Storm of Hope (Psionic Storm), Mirror Image (Hallucination), High Notes (Khaydarin Amulet), Hypnotic Stare (Mind Control), Bad Dream (Maelstrom), Deep Sleep (Argus Talisman) |
| Star Mill | Hot Filling (Scarab Damage), Bigger Oven (Reaver Capacity), Tailwind (Gravitic Drive) |
| Owl Observatory | Swift Wings (Gravitic Boosters), Big Binoculars (Sensor Array) |
| Orrery | Radar Ears (Apial Sensors), Afterburner (Gravitic Thrusters), Full Basket (Carrier Capacity), Bad Roll (Disruption Web), Loaded Dice (Argus Jewel) |
| Grand Clocktower | Rewind (Recall), Time Stop (Stasis Field), Grand Mainspring (Khaydarin Core) |

## Sound

There are only effects so far, no music and no voices. The mascots make short noises instead of speaking.

- To change a sound, edit the function of that name in `art-src/sfx/make_sfx.py` and run `python art-src/sfx/make_sfx.py name_of_sound`. To use a real recording, put it in place of the `.wav` file of the same name in `godot/art/sfx`, and do not run that command for it again.
- Who makes which sound: see `Attack`, `Cast` and `VoiceOf` in `Sound.cs`.
- Battle sounds come from where they happen. They fade away outside the screen, and what you cannot see is silent.
- The volume is on the settings page.

## Controls

- Left click selects, twice everybody of that kind on the screen. Hold the left button and drag for a box. `Shift` adds to the selection.
- To move the view: hold the mouse wheel down and drag the ground (best in a window), the arrow keys, the edge of the screen, or a click on the minimap. Turn the wheel to zoom.

The command card has 9 buttons as in StarCraft, with the key in the corner of each. Point at a button to see its price and what it does. Words with a meaning of their own (Penlight, Supply, Lookout, ...) are explained in boxes next to it, as on a playing card; KEYWORD TIPS in the settings turns that off. The numbers at the upper right explain themselves the same way.

- Units: `M` move, `S` stop, `A` attack, `P` patrol, `H` hold position. Workers: `G` gather, `R` repair (Justice), `B` basic buildings, `V` advanced buildings.
- Buttons for training, building and research use the key at their place on the keyboard: `Q W E` / `A S D` / `Z X C`.
- Advent: select The Cell, press `Q` for its hatchlings, then choose a unit.
- Abilities: press the key on the button, then left click on the target or on the minimap.
- While an order waits for its click, a line above the console says what to select, and the mouse pointer shows the order: one picture each for move, attack, patrol, harvest, build, unload, rally, abilities and abilities that help your own side. The pictures are in `Cursors.cs`, drawn with letters; the texts are in `PlayerControl.Prompt`.
- Patrol: `P`, then two clicks. The units go to the first point and then walk back and forth between the two, not to where they stood before. A blue line shows the way while the second point is chosen. The minimap works too.
- `Esc`: gives up choosing a target, goes back in a menu, or cancels what is in progress and returns the price. With nothing to cancel it pauses. `F10` always pauses.
- Right click on a unit, building or mine: a ring blinks around the target (red for enemies, green for your own, yellow for resources). Right click on one of your own units to follow it.
- Rally point: select a building that trains units and right click on the map; a dashed line leads there. New workers **do not start mining by themselves**. With the main building selected, right click on Penlight or on a refinery and they will (yellow line). The Cell keeps two points: a mine for workers, the ground for fighters. Right click on the building itself to remove the rally point.
- Sanallite and Big Sanallite: press `Z` to make a Fresh Bun or a Sanallite Pup. Without them they cannot fight. Right click on a Halo Fountain to refill shields.
- Justice: `L` lets a building without work take off, and `L` again chooses where it lands. In the air it follows a right click like a unit.
- Advent: select an Escape Tunnel, press `D` and choose a place on Gloom for the other end. Right click on either end with ground units to go through.
- Right click on your own transport or bunker to go inside. Justice workers: right click on a damaged building or machine of yours to repair it.
- `F5`: quick save. `F11`: full screen on and off. `Enter`: writes to the others in a match over the network.
- `Ctrl` + number: set a group. `Shift` + number: add the selected units to it. Number: select the group, twice to jump there. Every group has a picture above the minimap: the kind of unit in it that takes up the most supply, and how many units it has. A click does the same as the number, `Shift` + click adds the group to the selection.
- Under attack, the minimap shows a ping: red for buildings, orange for workers, yellow for fighters. `Space` jumps to the latest alarm, again for the one before; without an alarm it goes to the main base. `Backspace` always goes to the main base.
- New units, finished buildings and finished upgrades send a round wave over the minimap and the ground: green for units, blue for buildings, purple for upgrades. The bigger the unit, the wider and longer the wave.
- Idle units help when one of your units or buildings within their sight (at least 8 cells) is attacked. Units on hold (`H`), units on the move and workers do not.
- With many units selected the console shows 12 on each page. Click on a picture to select only that one.
