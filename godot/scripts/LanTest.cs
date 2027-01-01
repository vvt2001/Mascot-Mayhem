using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Net;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>
/// Two games that play with each other over the network of this computer, with real clicks and keys. Start both at about the same time:
/// -- --selftest --lan=host and -- --selftest --lan=join. What one does the other waits for, so there is nothing else that ties them together.
/// </summary>
public sealed partial class SelfTest
{
    /// <summary>As long and as wide as a name can be.</summary>
    private const string Visitor = "Guest MMMMMMMM";

    private async Task<bool> Until(Func<bool> done, double seconds, string name)
    {
        for (ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); !done();)
        {
            if (Time.GetTicksMsec() > end)
            {
                Check(false, $"{name} (never happened)");
                throw new TimeoutException($"{name}. {main.Lan?.Trouble} tick {main.Sim.Tick} {main.Hold} said: {string.Join(" | ", main.Talk.TakeLast(5).Select(t => $"{t.Who}: {t.Text}"))} shown: {Buttons} | {string.Join(" | ", Shown().OfType<Label>().Select(l => l.Text))}");
            }
            await Frames(1);
        }
        Check(true, name);
        return true;
    }

    private async Task Type(string text)
    {
        foreach (char c in text) foreach (bool down in (bool[])[true, false]) main.GetViewport().PushInput(new InputEventKey { Unicode = c, Pressed = down }, true);
        await Frames(2);
    }

    private bool There(string button) => Shown().Any(c => c is Button b && b.Text == button);
    private bool Reads(string text) => Shown().Any(c => c is Label l && l.Text.Contains(text));
    private string Buttons => string.Join(", ", Shown().OfType<Button>().Select(b => b.Text));
    private bool Said(string text) => main.Talk.Any(t => t.Text.Contains(text));
    private Entity[] Of(int player, Func<Entity, bool> f) => [.. main.Sim.Entities.Where(e => e.Alive && e.Owner == player && f(e))];

    /// <summary>Buttons, fields and lines of text are all inside the window, and none lies on another.</summary>
    private void InPlace(string what)
    {
        (string Name, Rect2 At)[] all = [.. Shown().Where(c => c is Button or LineEdit || c is Label { Text: not "" }).Where(c => c.GetParent() is not (Button or LineEdit))
            .Select(c => (c is Button b ? b.Text : c is LineEdit e ? $"[{e.Text}]" : ((Label)c).Text.Replace('\n', '/'), c.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, c.Size)))];
        var window = new Rect2(Vector2.Zero, main.Control.Size);
        string outside = string.Join(", ", all.Where(a => !window.Encloses(a.At)).Select(a => $"{a.Name} {a.At}")), over = string.Join(", ", all.SelectMany((a, i) => all.Skip(i + 1).Where(b => a.At.Grow(-1).Intersects(b.At.Grow(-1))).Select(b => $"{a.Name} {a.At} on {b.Name} {b.At}")));
        // The pixel font cannot shrink, so a word that is wider than its button would be cut
        string cut = string.Join(", ", Shown().OfType<Button>().Where(b => b.Text != "" && b.GetThemeDefaultFont().GetStringSize(Speech.In(b.Text), HorizontalAlignment.Left, -1, 10).X > b.Size.X - 6).Select(b => b.Text));
        Check(all.Length > 2 && outside == "" && over == "" && cut == "", $"{what}: everything has its place{(outside != "" ? "; outside: " + outside : "")}{(over != "" ? "; " + over : "")}{(cut != "" ? "; cut: " + cut : "")}");
    }

    private async Task Together(bool host)
    {
        foreach (string folder in (string[])[Archive.Folder(false), Archive.Folder(true)]) foreach (string old in System.IO.Directory.GetFiles(folder)) System.IO.File.Delete(old);   // user://selftest-lan-host, -join
        foreach (string old in System.IO.Directory.GetFiles(Journal.Folder, "out of sync*")) System.IO.File.Delete(old);
        System.IO.File.Delete(ProjectSettings.GlobalizePath(Settings.Path));
        Settings.Load();
        main.GetWindow().Size = new Vector2I(1280, 720);
        main.ShowMenu();
        await Frames(5);
        if (host) await Hosts(); else await Joins();
    }

    private async Task Hosts()
    {
        InPlace("the title in a small window");
        await Click(Middle("LAN MULTIPLAYER"));
        await Frames(3);
        Check(There("HOST GAME") && There("JOIN"), "LAN MULTIPLAYER leads to the open games");
        InPlace("the open games in a small window");
        LineEdit field = Shown().OfType<LineEdit>().First();
        Check(field.Text == "" && Main.PlayerName == "" && field.PlaceholderText == "Player", $"no name is given in advance ({field.Text})");
        await Click(Middle("HOST GAME"));
        await Until(() => main.Lan?.Room != null && There("START"), 5, "a game can be hosted without one");
        Check(main.Lan!.Room!.Name == "Player's game" && main.Lan.Room.Seats[0].Name == "Player", $"and the host is called Player ({main.Lan.Room.Name})");
        await Click(Middle("LEAVE"));
        await Until(() => main.Lan == null && There("HOST GAME"), 5, "LEAVE goes back to the open games");
        field = Shown().OfType<LineEdit>().First();
        await Click(field.GetGlobalTransformWithCanvas() * (field.Size / 2));
        field.SelectAll();
        await Type("Bánh Mì");
        Check(field.Text == "Banh Mi" && Main.PlayerName == "Banh Mi", $"a name can be entered, without accents ({field.Text})");
        await Click(Middle("JOIN"));
        Check(Reads(Speech.Vietnamese ? "Nhập địa chỉ hiện trong" : "Enter the address shown"), "JOIN without an address asks for one");
        await Click(Middle("HOST GAME"));
        await Until(() => main.Lan?.Room != null && There("START"), 5, "HOST GAME opens the room");
        Room Room() => main.Lan!.Room!;
        Check(Room().Name == "Banh Mi's game" && Room().Seats[0] is { Name: "Banh Mi", Kind: SeatKind.Person } && Find("START") is Button { Disabled: true }, "with one player in it, who cannot start alone");
        Check(There("ADD COMPUTER") && Reads("1 open seat") && !There("X") && !There("Open"), $"one button for computer players instead of a line for every free seat ({Buttons})");
        InPlace("the room for two");

        // The biggest table there is, with as much on it as there can be
        while (Room().Seats.Length != 8) { await Click(Middle($"{Archive.MapName(Room().Map).ToUpperInvariant()}  {Room().Seats.Length}P")); await Until(() => true, 1, "another map"); await Frames(5); }
        Check(Room().Teams && There("TWO TEAMS") && There("CREATURES: ON"), "eight seats, pets and teams");
        string Kinds() => string.Join("", Room().Seats.Select(s => s.Kind.ToString()[0]));
        string Teams() => string.Join("", Room().Seats.Where(s => s.Taken).Select(s => s.Team));
        await Click(Middle("ADD COMPUTER")); await Frames(5);
        Check(Kinds() == "PCOOOOOO" && Teams() == "01" && Reads("6 open seats") && Shown().OfType<Button>().Count(b => b.Text == "Computer") == 1, $"ADD COMPUTER brings one into the other team ({Kinds()}, {Teams()})");
        for (int i = 2; i < 8; i++) { await Click(Middle("ADD COMPUTER")); await Frames(5); }
        Check(Kinds() == "PCCCCCCC" && Teams() == "01010101" && !There("ADD COMPUTER") && !Reads("open seat") && Find("START") is Button { Disabled: false }, $"and the next ones in turn, until the room is full ({Teams()})");
        await Click(Middle("RANDOM", 1)); await Frames(5);
        await Click(Middle("NORMAL")); await Frames(5);
        Check(Room().Seats.Count(s => s.Team == 0) == 4, "the teams are even");
        await Click(Middle("TEAM 2")); await Frames(5);
        Check(Room().Seats[1] is { Faction: 0, Level: (int)AiLevel.Hard, Team: 0 }, $"with a faction, a level and a team ({Room().Seats[1]})");
        for (int i = 0; i < 5; i++) { main.Lan!.Say($"Line {i}: a long sentence with nothing much in it, but more than fits into one line of it"); await Frames(3); }
        foreach (Vector2I size in (Vector2I[])[new(1280, 720), new(1600, 900), new(1920, 1080)])
        {
            main.GetWindow().Size = size;
            await Frames(5);
            InPlace($"the full room in a window of {size.X}");
        }
        main.GetWindow().Size = new Vector2I(1280, 720);
        await Frames(3);

        await Click(Middle("X")); await Frames(5);
        Check(Kinds() == "PCCCCCCO" && Teams() == "0010101" && There("ADD COMPUTER") && Reads("1 open seat"), $"X takes one away, and the others move up ({Kinds()}, {Teams()})");
        await Click(Middle("ADD COMPUTER")); await Frames(5);
        Check(Room().Seats[7] is { Kind: SeatKind.Computer, Team: 1 }, "the next one fills the smaller team");

        // The table of this test: a corner each, everybody against everybody. On the way there the map for two leaves one of the computer players
        await Click(Middle("TWO TEAMS")); await Frames(5);
        while (Room().Seats.Length != 4) { await Click(Middle($"{Archive.MapName(Room().Map).ToUpperInvariant()}  {Room().Seats.Length}P")); await Frames(5); }
        Check(Room() is { Teams: false, Map: MapKind.Quartet } && Kinds() == "PCOO", $"a smaller map keeps as many as fit ({Kinds()})");

        await Until(() => Room().Persons == 2, 30, "somebody comes in");
        await Click(Middle("X")); await Frames(5);
        Check(Kinds() == "PPOO" && Shown().OfType<Button>().Count(b => b.Text == "X") == 1, $"the guest moves up when the computer player goes ({Kinds()})");
        await Click(Middle("ADD COMPUTER")); await Frames(5);
        Check(Kinds() == "PPCO", "and another one comes behind");
        Check(Room().Seats[1].Name == Visitor && Find("START") is Button { Disabled: true } && Reads(Speech.In($"{Visitor} is not ready")), "and is not ready yet");
        InPlace("the room with a guest");
        await Until(() => Said("Hello there"), 10, "the guest says something");
        await Click(Middle("RANDOM")); await Frames(5);
        await Until(() => Room().Seats[1] is { Ready: true, Faction: 1 }, 10, "the guest chooses Justice and is ready");
        await Click(Middle("START"));
        await Until(() => main.Online && main.Sim.Tick > 0, 20, "START begins the match for both");
        main.Control.EdgeScroll = false;
        Check(main.Human == 0 && main.Sim.Players.Length == 3 && main.Match.Computers.Count(c => c != null) == 1 && main.Sim.Players[0].Faction == 0, "three players, one of them the computer");
        InPlaceMatch();

        Entity hq = Of(0, e => e.Def.IsHq)[0];
        await Click(Screen(main.World.At(hq.Pos)));
        Check(main.Control.Selection.SequenceEqual([hq.Id]), "a click selects");
        await Press(Key.Q); await Press(Key.Q);
        await Until(() => hq.TrainQueue.Count == 1, 5, "an order comes back from the host and is carried out");
        await Until(() => Of(1, e => e.TrainQueue.Count > 0).Length > 0, 15, "the order of the other player is carried out here, too");

        // Talking
        Vector3 before = main.World.Where.At;
        await Press(Key.Enter);
        Check(main.Hud.Typing, "Enter opens the line to write in");
        int had = main.Control.Selection.Count;
        await Type("good luck sas");
        await Press(Key.S);
        Check(main.Control.Selection.Count == had && main.Hud.Typing, "letters are no orders then");
        await Press(Key.Enter);
        Check(!main.Hud.Typing, "Enter sends it");
        await Until(() => main.Talk.Any(t => t is { Who: "Banh Mi", Text: "good luck sas" }) && Reads("Banh Mi: good luck"), 5, "and it is on the screen");
        await Until(() => Said("you too"), 15, "the other one answers");
        await Press(Key.F5);
        Check(Reads("cannot be saved") && Archive.List(false).Count == 0, "a match with others is not saved");
        await Until(() => !Reads("cannot be saved"), 6, "the message goes away");

        // A pause: asked for here, ended there
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Frames(3);
        Check(There("RETURN TO MATCH") && There("PAUSE FOR ALL") && There("LEAVE MATCH") && !There("SAVE GAME") && !There("LOAD GAME"), $"the menu of a match with others ({Buttons})");
        InPlace("this menu");
        int tick = main.Sim.Tick;
        await Until(() => main.Sim.Tick > tick + 10, 5, "the battle goes on behind it");
        await Click(Middle("PAUSE FOR ALL"));
        await Until(() => main.Hold.Kind == HoldKind.Paused && Reads("paused the match"), 5, "PAUSE FOR ALL");
        await Frames(30);
        (tick, ulong clock) = (main.Sim.Tick, Time.GetTicksMsec());
        while (Time.GetTicksMsec() < clock + 700) await Frames(1);
        Check(main.Sim.Tick == tick && main.Pace == 0, "nothing moves");
        await Until(() => main.Hold.Kind == HoldKind.None && main.Sim.Tick > tick + 5, 15, "until somebody says GO ON");

        // A computer that hangs for a while, there and then here
        await Until(() => main.Hold.Kind == HoldKind.Waiting && Reads($"Waiting for {Visitor}"), 15, "everybody waits for a computer that hangs");
        InPlace("waiting for it");
        await Until(() => main.Hold.Kind == HoldKind.None, 15, "and goes on with it");
        System.Threading.Thread.Sleep(4000);

        // The guest leaves: a computer player takes over
        await Until(() => main.Match.Computers[1] != null, 30, "the guest leaves, and a computer player takes over");
        Check(Reads($"A computer player replaces {Visitor}") && Said($"{Visitor} left") && main.Sim.Winner == -1 && main.Lan!.Apart < 0, "the others are told");
        Main.Hurry = 6;   // shorter matches are not kept as a replay
        await Until(() => main.Sim.Tick > 24 * 32, 30, "the match goes on");
        Main.Hurry = 1;
        GD.Print($"      {main.Sim.Tick} ticks, no word about being out of sync");

        await Press(Key.Escape);
        if (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Click(Middle("LEAVE MATCH"));
        Check(There("REALLY LEAVE?") && main.Online, "leaving takes two clicks");
        await Click(Middle("REALLY LEAVE?"));
        await Frames(5);
        Check(main.Lan == null && main.Table == null && There("PLAY"), "then the table is gone, and the title is back");
        Archive.Flush();
        Check(Archive.List(true) is [{ } film] && Main.SetupOf(film.Info).Names is ["Banh Mi", Visitor, ""] && Archive.List(false).Count == 0, $"there is a replay with the names, and no save ({Archive.List(true).Count}, {Archive.List(false).Count})");
        await Click(Middle("REPLAYS"));
        await Frames(5);
        Check(Reads(Visitor), "the list of replays knows them, too");
        await Click(Middle("WATCH"));
        await Frames(5);
        Check(main.Replay != null && !main.Online && main.NameOf(1) == Visitor, "and the replay can be watched");
        main.Speed = 8;
        await Until(() => main.Sim.Tick >= main.Replay!.End || !main.Running, 60, "until its end, where it is the same as the match was");
        main.ShowMenu();
        await Frames(3);

        // A duel. Whoever leaves it has lost it
        await Click(Middle("LAN MULTIPLAYER")); await Frames(3);
        RoomPage.Map = MapKind.Duet;
        await Click(Middle("HOST GAME"));
        await Until(() => main.Lan?.Room is { Persons: 2 } r && r.Seats[1].Ready, 30, "the guest is back for a duel");
        Main.Hurry = 3;
        await Click(Middle("START"));
        await Until(() => main.Online && main.Sim.Tick > 24 * 11, 30, "which begins");
        Check(main.Sim.Players.Length == 2, "between two");
        await Until(() => main.Sim.Winner == 0, 30, "the guest leaves and has lost");
        await Frames(3);
        Check(main.Hud.OverlayShown && There("BACK TO LOBBY") && !There("PLAY AGAIN"), $"the winner can go back to the room ({Buttons})");
        await Click(Middle("BACK TO LOBBY"));
        await Frames(3);
        Check(There("START") && main.Lan!.Room is { Persons: 1, Playing: false }, "which is still open");

        // Again, and this time the host is the one who goes
        await Until(() => main.Lan?.Room is { Persons: 2 } r && r.Seats[1].Ready, 30, "the guest comes once more");
        await Click(Middle("START"));
        await Until(() => main.Online && main.Sim.Tick > 24 * 5, 30, "the third match begins");
        await Until(() => Said("your turn"), 20, "the guest says when");
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Click(Middle("LEAVE MATCH"));
        Check(Reads("continues alone with computer players"), "the host is told what happens to the others");
        await Click(Middle("REALLY LEAVE?"));
        await Frames(5);
        Check(main.Table == null, "the host is gone");

        // One computer comes to another result than the other. It never should, so somebody has to help
        await Click(Middle("LAN MULTIPLAYER")); await Frames(3);
        await Click(Middle("HOST GAME"));
        await Until(() => main.Lan?.Room is { Persons: 2 } r && r.Seats[1].Ready, 30, "the guest is there for the last one");
        await Click(Middle("START"));
        await Until(() => main.Online && main.Sim.Tick > 24 * 3, 30, "which begins");
        main.Sim.Players[0].Minerals++;
        await OutOfStep();
    }

    private async Task OutOfStep()
    {
        await Until(() => main.Lan!.Apart >= 0 && main.Hud.OverlayShown, 20, "two different matches are found out");
        await Frames(3);
        InPlace("OUT OF SYNC");
        Check(Reads("OUT OF SYNC") && There("BACK TO LOBBY") && System.IO.Directory.GetFiles(Journal.Folder, "out of sync*").Length == 1, $"the player hears of it, and there is something to look into ({Buttons})");
        await Click(Middle("BACK TO LOBBY"));
        await Frames(5);
        Check(main.Lan is { Open: true, Room.Playing: false } && There("LEAVE"), "back in the room");
        for (ulong clock = Time.GetTicksMsec(); Time.GetTicksMsec() < clock + 1000;) await Frames(1);
    }

    private async Task Joins()
    {
        Main.PlayerName = Visitor;
        async Task Enter(string name, string map, string seats)
        {
            await Until(() => There("LAN MULTIPLAYER"), 5, "the title");
            await Click(Middle("LAN MULTIPLAYER"));
            await Until(() => Reads("Banh Mi's game") && Reads(map) && Reads(seats) && Shown().OfType<Button>().Any(b => b is { Text: "JOIN", Disabled: false } && b.Size.X > 100), 30, name);
            await Frames(3);
            InPlace("the list with a game in it");
            Button join = Shown().OfType<Button>().First(b => b is { Text: "JOIN", Disabled: false } && b.Size.X > 100);
            await Click(join.GetGlobalTransformWithCanvas() * (join.Size / 2));
            await Until(() => main.Lan?.Room != null && There("READY"), 15, "JOIN leads into the room");
        }

        // By a wrong address first
        await Click(Middle("LAN MULTIPLAYER")); await Frames(3);
        LineEdit field = Shown().OfType<LineEdit>().Last();
        await Click(field.GetGlobalTransformWithCanvas() * (field.Size / 2));
        await Type("not an address");
        await Press(Key.Enter);
        await Until(() => Reads("This is not a valid address"), 8, "nonsense for an address is refused");
        await Press(Key.Escape); await Press(Key.Escape);
        Check(There("PLAY"), "Esc goes back to the title");

        await Enter("the game of the host is in the list by itself", "QUARTET", "2 of 4");
        Room Room() => main.Lan!.Room!;
        await Until(() => main.Lan!.You == 1 && Room().Seats[2].Kind == SeatKind.Computer, 15, "a place further up when the host takes the computer player away");
        Check(!There("ADD COMPUTER") && !There("X") && Reads("1 open seat"), $"only the host adds and removes ({Buttons})");
        Check(main.Lan!.You == 1 && Room().Seats[1].Name == Visitor && Find("QUARTET  4P") is Button { Disabled: true }, "the second seat; only the host changes the map");
        InPlace("the room of a guest");
        Check(Shown().OfType<LineEdit>().Any(), "there is a line to write in");
        LineEdit line = Shown().OfType<LineEdit>().First();
        await Click(line.GetGlobalTransformWithCanvas() * (line.Size / 2));
        await Type("Hello there");
        await Press(Key.Enter);
        await Until(() => Said("Hello there") && line.Text == "", 5, "what is said comes back");
        await Click(Middle("RANDOM", Room().Seats[0].Faction < 0 ? 1 : 0)); await Frames(20);
        while (Room().Seats[1].Faction != 1) { await Click(Middle(((string[])["RANDOM", "ADVENT", "JUSTICE", "PROMISE"])[Room().Seats[1].Faction + 1], Room().Seats[0].Faction == Room().Seats[1].Faction ? 1 : 0)); await Until(() => true, 1, "the next faction"); for (int i = 0; i < 40; i++) await Frames(1); }
        await Click(Middle("READY"));
        await Until(() => Room().Seats[1].Ready && There("CANCEL READY"), 5, "READY");
        await Until(() => main.Online && main.Sim.Tick > 0, 30, "the match begins");
        main.Control.EdgeScroll = false;
        Check(main.Human == 1 && main.Sim.Players[1].Faction == 1 && main.SideOf(1) == 0 && main.NameOf(0) == "Banh Mi", "as the second player, in blue, with the other one's name");
        InPlaceMatch();
        Entity hq = Of(1, e => e.Def.IsHq)[0];
        await Click(Screen(main.World.At(hq.Pos)));
        Check(main.Control.Selection.SequenceEqual([hq.Id]), "the view starts at the own base");
        await Press(Key.Q);
        await Until(() => hq.TrainQueue.Count > 0, 5, "the headquarters trains");
        await Until(() => Said("good luck sas"), 20, "the other one wishes luck");
        await Press(Key.Enter);
        await Type("you too");
        await Press(Key.Enter);
        await Until(() => main.Hold.Kind == HoldKind.Paused && Reads("Banh Mi paused the match"), 20, "the other one pauses");
        int tick = main.Sim.Tick;
        for (ulong clock = Time.GetTicksMsec(); Time.GetTicksMsec() < clock + 2500;) await Frames(1);
        Check(main.Sim.Tick <= tick + 3, "and it stands still here, too");
        InPlace("the pause");
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Frames(3);
        Check(There("UNPAUSE"), $"the menu has UNPAUSE ({Buttons}; {main.Hold}; open {main.Lan?.Open} {main.Lan?.Trouble} alone {main.Lan?.Alone} online {main.Online} tick {main.Sim.Tick} was {tick} winner {main.Sim.Winner} said {string.Join(" | ", main.Talk.TakeLast(4).Select(t => t.Text))})");
        await Click(Middle("UNPAUSE"));
        await Until(() => main.Hold.Kind == HoldKind.None && main.Sim.Tick > tick + 24 * 3, 15, "UNPAUSE");
        System.Threading.Thread.Sleep(4000);
        await Until(() => main.Hold.Kind == HoldKind.Host && Reads("Connection to the host lost"), 15, "a host that hangs is noticed as well");
        await Until(() => main.Hold.Kind == HoldKind.None, 15, "until it is back");
        tick = main.Sim.Tick;
        await Until(() => main.Sim.Tick > tick + 24, 10, "the match goes on");
        Check(main.Lan!.Apart < 0, "both agree");
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Click(Middle("LEAVE MATCH"));
        Check(Reads("A computer player will take your place"), "leaving is explained");
        await Click(Middle("REALLY LEAVE?"));
        await Frames(5);
        Check(main.Lan == null && There("PLAY"), "back at the title");

        // The duel
        await Enter("the next game is in the list", "DUET", "1 of 2");
        await Click(Middle("READY"));
        await Until(() => main.Online && main.Sim.Tick > 24 * 12, 30, "the duel begins");
        while (!main.Hud.OverlayShown) await Press(Key.Escape);
        await Click(Middle("LEAVE MATCH"));
        Check(Reads("Leaving now counts as a defeat"), "leaving a duel is losing it");
        await Click(Middle("REALLY LEAVE?"));
        await Frames(5);

        // The host goes away in the middle of it
        await Enter("the room is open again", "DUET", "1 of 2");
        await Click(Middle("READY"));
        await Until(() => main.Online && main.Sim.Tick > 24 * 6, 30, "the third match begins");
        await Press(Key.Enter);
        await Type("your turn");
        await Press(Key.Enter);
        await Until(() => main.Lan is { Open: false }, 20, "the host is gone");
        await Until(() => main.Sim.Winner == 1, 15, "which wins the duel");
        await Frames(3);
        Check(main.Hud.OverlayShown && !There("BACK TO LOBBY") && There("LEAVE GAME") && Reads("VICTORY"), $"and there is no room to go back to ({Buttons})");
        await Click(Middle("LEAVE GAME"));
        await Frames(5);
        Check(main.Lan == null && There("PLAY"), "the title again");
        Archive.Flush();
        Check(Archive.List(true).Count == 0 && Archive.List(false).Count == 0, $"such short matches leave nothing behind ({Archive.List(true).Count}, {Archive.List(false).Count})");

        await Enter("one more game", "DUET", "1 of 2");
        await Click(Middle("READY"));
        await Until(() => main.Online && main.Sim.Tick > 24, 30, "the last match begins");
        await OutOfStep();
    }

    private void InPlaceMatch()
    {
        NameList names = Shown().OfType<NameList>().First();
        var at = names.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, names.Size);
        string on = string.Join(", ", Shown().Where(c => c != names && c is Label { Text: not "" } or Button or Minimap && !names.IsAncestorOf(c) && (c.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, c.Size)).Intersects(at)).Select(c => c is Label l ? l.Text : c.Name.ToString()));
        Check(on == "" && new Rect2(Vector2.Zero, main.Control.Size).Encloses(at), $"the list of names lies on nothing else ({at}) {on}");
    }
}

/// <summary>Matches of two or more games against each other, much faster than life: one with --storm=60 --lan=host, the others with --storm=60 --lan=join. Good and senseless
/// orders, clicks and keys at random, and people who leave whenever they like. The host compares what all of them have come to, once in every second of the match.</summary>
public sealed partial class LanStorm(Main main)
{
    private int _matches, _ticks, _bad, _left;
    private readonly HashSet<string> _known = [];

    public async Task Run(int seconds, int seed, bool host, int guests)
    {
        ulong end = Time.GetTicksMsec() + (ulong)seconds * 1000;
        main.GetWindow().Size = new Vector2I(1600, 900);
        Main.Hurry = 10;
        var dice = new Random(seed + (host ? 0 : 5000));
        while (Time.GetTicksMsec() < end)
        {
            var errors = new Errors();
            OS.AddLogger(errors);
            try { if (host) await Host(dice, guests, end); else await Join(dice, end); }
            catch (Exception e) { GD.PrintErr($"match {_matches}, tick {main.Sim.Tick}: {e}"); _bad++; }
            OS.RemoveLogger(errors);
            if (errors.Count > 0) { _bad++; if (_known.Add(errors.First)) GD.Print($"ERROR match {_matches}, tick {main.Sim.Tick}, {errors.Count} times: {errors.First}"); }
        }
        main.LeaveTable();
        GD.Print($"LAN STORM {_matches} matches, {_ticks / (60 * Sim.TicksPerSecond)} minutes played, left {_left} times, {_bad} with errors");
        Sound.Hush();
        main.ShowMenu();
        await main.ToSignal(main.GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        main.GetTree().Quit(_bad == 0 && _matches > 0 ? 0 : 1);
    }

    private async Task Frame() => await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Host(Random dice, int guests, ulong end)
    {
        MapKind map = guests > 1 || dice.Next(3) > 0 ? (MapKind)dice.Next(1, 4) : MapKind.Duet;
        if (main.HostGame(map, dice.Next(3) > 0, dice.Next(2) == 0) is { Length: > 0 } why) throw new InvalidOperationException(why);
        main.ShowMenu();
        while (main.Lan!.Room is not { } r || r.Persons <= guests || r.Seats.Any(s => s is { Kind: SeatKind.Person, Ready: false })) { if (Time.GetTicksMsec() > end) return; await Frame(); }
        for (int i = 0; i < main.Table!.Room.Seats.Length; i++)
            if (main.Table.Room.Seats[i].Kind == SeatKind.Open && dice.Next(3) > 0) main.Table.Set(i, SeatKind.Computer, dice.Next(-1, 3), dice.Next(2), dice.Next(4));
        for (int i = 0; i < 20 && main.Table.Room.Trouble != ""; i++) { main.Lan.Choose(dice.Next(-1, 3), dice.Next(2), true); await Frame(); }
        if (main.Table.Room.Trouble != "") return;   // all in one team
        main.Table.Begin((ulong)dice.NextInt64());
        await Play(dice, end);
    }

    private async Task Join(Random dice, ulong end)
    {
        Link? link = null;
        while (link == null)
        {
            if (Time.GetTicksMsec() > end) return;
            Task<Link> call = LanClient.Connect("127.0.0.1", 1000, default);
            while (!call.IsCompleted) await Frame();
            if (call.IsCompletedSuccessfully) link = call.Result; else for (int i = 0; i < 20; i++) await Frame();
        }
        Main.PlayerName = $"Guest {System.Environment.ProcessId % 1000}";
        main.JoinGame(link);
        while (main.Lan is { Open: true, Room: null }) await Frame();
        if (main.Lan is not { Open: true }) { main.LeaveTable(); for (int i = 0; i < 60; i++) await Frame(); return; }   // it plays already
        main.ShowMenu();
        main.Lan.Choose(dice.Next(-1, 3), dice.Next(2), true);
        while (main.Lan is { Open: true } && !main.Online) { if (Time.GetTicksMsec() > end) return; await Frame(); }
        if (main.Online) await Play(dice, end);
    }

    /// <summary>Somebody who can play gives good orders, and somebody who cannot gives the rest.</summary>
    private async Task Play(Random dice, ulong end)
    {
        while (!main.Online) { if (main.Lan is not { Open: true }) return; await Frame(); }
        Match match = main.Match;
        main.Control.EdgeScroll = false;
        var good = new SimpleAi(main.Human, AiLevel.Hard);
        var orders = new List<Command>();
        int until = dice.Next(2) == 0 ? dice.Next(200, 1500) : dice.Next(1500, 9000), thought = -1;
        _matches++;
        while (main.Match == match && main.Lan != null && main.Sim.Winner == -1 && main.Sim.Tick < until && Time.GetTicksMsec() < end)
        {
            if (main.Lan.Apart >= 0) throw new InvalidOperationException($"Out of step at tick {main.Lan.Apart}");
            if (main.Broken) throw new InvalidOperationException("The rules failed, see above");
            if (main.Sim.Tick != thought && !main.Sim.Players[main.Human].Defeated)
            {
                thought = main.Sim.Tick;
                orders.Clear();
                good.Think(main.Sim, orders);
                if (dice.Next(4) == 0) Monkey.Play(main.Sim, main.Human, dice, orders, false);
                foreach (Command c in orders) main.Send(c);
            }
            if (dice.Next(6) == 0) Storm.Choose(main, dice);
            if (dice.Next(30) == 0) main.World.Focus(new Vector3(dice.Next(main.Sim.Map.Size), 0, dice.Next(main.Sim.Map.Size)));
            if (dice.Next(4) == 0) Storm.Touch(main, dice);
            if (dice.Next(400) == 0) main.Lan?.Say(new string((char)('a' + dice.Next(26)), dice.Next(1, 90)));
            if (dice.Next(1500) == 0) main.Lan?.Pause(true); else if (main.Hold.Kind == HoldKind.Paused && dice.Next(40) == 0) main.Lan?.Pause(false);
            await Frame();
        }
        if (main.Lan is { Apart: >= 0 } apart) throw new InvalidOperationException($"Out of step at tick {apart.Apart}");
        _ticks += match.Sim.Tick;
        for (int i = 0; i < 30; i++) await Frame();   // the end of it on the screen
        if (match.Sim.Winner == -1) _left++;
        main.LeaveTable();
        main.ShowMenu();
    }
}
