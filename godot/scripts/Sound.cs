using System;
using System.Collections.Generic;
using Game.Sim;
using Godot;

namespace HoloRts;

/// <summary>Plays the sound effects. The files come from art-src/sfx/make_sfx.py; the names here are their names.
/// Sounds in the world come from their side of the screen and fade out beyond its edges. In a big battle only so many
/// play at once, and one kind of sound never crowds out the rest.</summary>
public partial class Sound(Main main) : Node
{
    private const int WorldVoices = 28, PanelVoices = 8, SameAtOnce = 4;
    private const string Bus = "SFX";
    public static readonly int[] Steps = [0, 25, 50, 75, 100];

    private static Sound? _it;
    private static int _percent = 75;

    private sealed class Voice { public AudioStreamPlayer2D Player = null!; public string Name = ""; public float Loud; }
    private readonly List<Voice> _world = [];
    private readonly List<AudioStreamPlayer> _panel = [];
    private AudioStreamPlayer _speaker = null!;
    private readonly Dictionary<string, AudioStream> _files = [];
    private readonly Dictionary<string, ulong> _last = [];
    /// <summary>How often each sound was played, for the self-test.</summary>
    public static readonly Dictionary<string, int> Played = [];

    public Sound() : this(null!) { }

    public override void _Ready()
    {
        _it = this;
        ProcessMode = ProcessModeEnum.Always;
        if (AudioServer.GetBusIndex(Bus) < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, Bus);
            AudioServer.AddBusEffect(AudioServer.BusCount - 1, new AudioEffectHardLimiter { CeilingDb = -0.5f });
        }
        for (int i = 0; i < WorldVoices; i++)
        {
            // How loud it is far away is worked out below, so the player itself only has to pan.
            var p = new AudioStreamPlayer2D { Bus = Bus, MaxDistance = 100_000, Attenuation = 0.0001f, PanningStrength = 0.8f };
            AddChild(p);
            _world.Add(new Voice { Player = p });
        }
        for (int i = 0; i < PanelVoices; i++) { var p = new AudioStreamPlayer { Bus = Bus }; AddChild(p); _panel.Add(p); }
        AddChild(_speaker = new AudioStreamPlayer { Bus = Bus });
        _percent = Mathf.Clamp(Settings.Get("sound", "volume", _percent), 0, 100);
        Apply();
        _last["hover"] = Time.GetTicksMsec() + 400;   // the first button is lit by the game, not by the player
    }

    public override void _ExitTree()
    {
        Hush();
        _files.Clear();
        _it = null;
    }

    public static void Hush()
    {
        foreach (Voice v in _it?._world ?? []) v.Player.Stream = null;
        foreach (AudioStreamPlayer p in _it?._panel ?? []) p.Stream = null;
        if (_it != null) _it._speaker.Stream = null;
    }

    public static int Volume
    {
        get => _percent;
        set
        {
            _percent = value;
            Apply();
            Settings.Set("sound", "volume", value);
        }
    }

    private static void Apply()
    {
        int bus = AudioServer.GetBusIndex(Bus);
        AudioServer.SetBusMute(bus, _percent == 0);
        AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(0.01f, _percent * _percent / 10_000f)));   // ears hear steps like these as even
    }

    /// <summary>Records everything that is played from now on, to measure it.</summary>
    public static AudioEffectRecord Record()
    {
        var tape = new AudioEffectRecord();
        AudioServer.AddBusEffect(AudioServer.GetBusIndex(Bus), tape);
        tape.SetRecordingActive(true);
        return tape;
    }

    private AudioStream? Load(string name)
    {
        if (!_files.TryGetValue(name, out AudioStream? s))
        {
            s = GD.Load<AudioStream>($"res://art/sfx/{name}.wav");
            if (s != null) _files[name] = s;
        }
        return s;
    }

    /// <summary>False if the same sound has just been played.</summary>
    private bool Again(string name, ulong wait)
    {
        ulong now = Time.GetTicksMsec();
        if (_last.TryGetValue(name, out ulong last) && now < last + wait) return false;
        _last[name] = now;
        Played[name] = Played.GetValueOrDefault(name) + 1;
        return true;
    }

    // ---- Interface ----

    /// <summary>A sound of the interface, the same wherever the camera is.</summary>
    public static void Play(string name, float volume = 1, ulong wait = 60)
    {
        if (_it == null || !_it.Again(name, wait)) return;
        if (name == "click") _it._last["hover"] = Time.GetTicksMsec() + 80;   // a click opens a page, which lights a button
        AudioStreamPlayer p = _it._panel.Find(x => !x.Playing) ?? _it._panel[0];
        p.Stream = _it.Load(name);
        p.VolumeDb = Mathf.LinearToDb(volume);
        p.Play();
    }

    /// <summary>A little cry of a unit. One at a time, so that quick clicking does not turn into noise.</summary>
    public static void Speak(EntityDef d, bool order, float volume = 0.8f, ulong wait = 180)
    {
        if (_it == null || d.IsMine || d.IsMissile || d.IsShot) return;
        (string who, float pitch) = d.Kind == EntityKind.Building ? (d.Faction switch { 0 => "select_advent", 1 => "select_justice", _ => "select_promise" }, 1) : VoiceOf(d.Id);
        string name = d.Kind == EntityKind.Building || !order ? who : who + "_order";
        if (!_it.Again(name, wait)) return;
        _it._speaker.Stream = _it.Load(name);
        _it._speaker.PitchScale = pitch * (0.97f + GD.Randf() * 0.06f);
        _it._speaker.VolumeDb = Mathf.LinearToDb(volume);
        _it._speaker.Play();
    }

    /// <summary>The family of a mascot and how deep it sounds: bigger is lower.</summary>
    private static (string, float) VoiceOf(string id) => id switch
    {
        "novelite" => ("voice_shade", 1.1f), "novelite_balloon" => ("voice_shade", 0.75f),
        "ruffian" => ("voice_pup", 1),
        "pebble" => ("voice_stone", 1.15f), "pebble_spike" => ("voice_stone", 0.85f),
        "jailbird" => ("voice_bird", 1), "jailbird_chick" => ("voice_bird", 1.35f), "jailbird_warden" => ("voice_bird", 0.62f), "jailbird_storm" => ("voice_bird", 0.8f),
        "page" => ("voice_book", 1.15f), "bookwyrm" => ("voice_book", 0.8f), "living_page" => ("voice_book", 1.5f),
        "novelknight" => ("voice_knight", 1),
        "otomo_worker" => ("voice_otomo", 1.12f), "otomo_medic" => ("voice_otomo", 1.22f), "otomo_hellbat" => ("voice_otomo", 0.82f), "otomo_ghost" => ("voice_otomo", 0.9f), "otomo_corrupt" => ("voice_otomo", 0.6f), "otomo_marine" => ("voice_otomo", 1),
        "grem_mech" => ("voice_grem", 0.75f), "grem" => ("voice_grem", 1),
        "rosarian" => ("voice_rose", 1), "rosarian_siege" => ("voice_rose", 0.85f),
        "chattini_dropship" => ("voice_chattini", 0.88f), "chattini_vessel" => ("voice_chattini", 1.15f), "chattini_valkyrie" => ("voice_chattini", 0.94f), "chattini_cruiser" => ("voice_chattini", 0.68f), "chattini_wraith" => ("voice_chattini", 1),
        "sapling" => ("voice_leaf", 1.1f), "sapling_lift" => ("voice_leaf", 0.78f),
        "brat" => ("voice_rat", 1), "brat_pilot" => ("voice_rat", 0.9f), "brat_dicer" => ("voice_rat", 1.12f),
        "kronie" => ("voice_clock", 1), "kronie_timekeeper" => ("voice_clock", 0.75f),
        "irystocrat" => ("voice_note", 1), "irystocrat_seraph" => ("voice_note", 0.75f),
        "hooman" => ("voice_owl", 1), "hooman_lookout" => ("voice_owl", 1.25f), "hooman_nightmare" => ("voice_owl", 0.65f),
        "sanallite" => ("voice_dog", 1), "sanallite_big" => ("voice_dog", 0.7f), "sanallite_pup" => ("voice_dog", 1.4f),
        "ancient_arm" => ("voice_shade", 0.55f),
        _ => ("voice_otomo", 1),
    };

    // ---- World ----

    /// <summary>1 on screen, less and less beyond its edges, 0 when far away.</summary>
    private float Nearness(Vector2 at)
    {
        Vector2 size = main.Control.Size, off = (at - size / 2).Abs() - size / 2;
        float beyond = Mathf.Max(0, Mathf.Max(off.X, off.Y)) / size.Y;
        return Mathf.Clamp(1 - beyond / 0.6f, 0, 1);
    }

    /// <summary>A sound at a place on the map. least: how loud it is at any distance.</summary>
    private void At(string name, Vector3 place, float volume = 1, float pitch = 1, ulong wait = 45, float least = 0)
    {
        Vector2 at = main.World.ToScreen(place);
        volume *= 0.85f * Mathf.Max(least, Nearness(at));
        if (volume < 0.03f) return;
        int same = 0;
        Voice? free = null, weakest = null;
        foreach (Voice v in _world)
        {
            if (!v.Player.Playing) { free ??= v; continue; }
            if (v.Name == name) same++;
            if (weakest == null || v.Loud < weakest.Loud) weakest = v;
        }
        if (same >= SameAtOnce || free == null && weakest!.Loud >= volume || !Again(name, wait)) return;
        Voice voice = free ?? weakest!;
        (voice.Name, voice.Loud) = (name, volume);
        voice.Player.Stream = Load(name);
        voice.Player.Position = at;
        voice.Player.VolumeDb = Mathf.LinearToDb(volume);
        voice.Player.PitchScale = pitch * (0.94f + GD.Randf() * 0.12f);
        voice.Player.Play();
    }

    /// <summary>The fight behind the menu is silent.</summary>
    private static bool Off(Main m) => _it == null || m.Hud == null;

    /// <summary>For an event of the simulation that the player can see.</summary>
    public static void Event(Main m, SimEvent e, Vector3 at)
    {
        if (Off(m)) return;
        if (e.Type == SimEventType.Attack) _it!.Attack(e, at);
        else if (e.Type == SimEventType.Impact) { if (e.Def.Id == "jailbird_warden") _it!.At("heavy", at, 1, 0.8f); }   // all others have it in the sound of the shot
        else if (e.Type == SimEventType.Bounce) _it!.At("feather", at, 0.6f, 1.2f);
        else if (e.Type == SimEventType.Heal && e.Def.IsBattery) _it!.At("refill", at, 0.8f, 1, 280);
        else if (e.Type == SimEventType.Heal && e.Def.IsWorker) _it!.At("tool", at, 0.7f, 1.1f, 200);
        else if (e.Type == SimEventType.Heal) _it!.At("heal", at, 0.8f, 1, 350);
        else if (e.Type == SimEventType.Launch) _it!.At(e.Def.IsShot ? "oven" : "comet", m.World.At(e.From), e.Def.IsShot ? 0.9f : 0.5f, e.Def.IsShot ? 1 : 0.7f);
        else if (e.Type == SimEventType.Recalled) _it!.At("recalled", at, 0.9f, 1, 150);
        else if (e.Type is SimEventType.Lifted or SimEventType.Landed) _it!.At("haul", at, 0.9f, e.Type == SimEventType.Lifted ? 1 : 0.85f, 150);
        else if (e.Type == SimEventType.Tunneled) { _it!.At("burrow", m.World.At(e.From), 0.5f, 1.2f, 160); _it!.At("dig", at, 0.6f, 1, 160); }
        else if (e.Type == SimEventType.Cast) _it!.Cast(m.Data.Abilities[e.What], e, at);
        else if (e.Type == SimEventType.Death) _it!.Death(e.Def, at);
        else if (e.Type == SimEventType.NukeLanded) _it!.At("verdict", at, 1.4f, 1, 45, 0.6f);
        else if (e.Type >= SimEventType.PetNear) _it!.Pet(m, e, at);
    }

    /// <summary>An Abyss Tentacle dives into the ground.</summary>
    public static void Dives(Main m, Vector3 at) { if (!Off(m)) _it!.At("dig", at, 0.7f); }

    /// <summary>A Giga Cannon begins to charge.</summary>
    public static void Charges(Main m, Vector3 at) { if (!Off(m)) _it!.At("charge", at); }

    /// <summary>A building touches the ground.</summary>
    public static void SetDown(Main m, Vector3 at) { if (!Off(m)) _it!.At("set_down", at); }

    /// <summary>Work on a building has begun.</summary>
    public static void Placed(Main m, EntityDef d, Vector3 at) { if (!Off(m)) _it!.At(d.Faction >= 0 && m.Data.Factions[d.Faction].WarpsIn ? "warp" : "place", at); }

    /// <summary>First the warning, then the skill itself, each in its own way.</summary>
    private void Skill(Main m, SimEvent e, Vector3 at)
    {
        SkillKind kind = m.Data.Pets.Kinds[e.What].Skills[e.Target].Kind;
        Vector3 from = m.World.At(e.From);
        if (e.Type == SimEventType.SkillNear)
        {
            if (kind == SkillKind.Egg) { At("poof_big", from, 1.1f, 0.7f); At("flame", from, 1, 0.7f); return; }
            At("omen", from, 0.9f, 1, 400);
            if (kind == SkillKind.Exam) At("bell", from, 1.1f, 1, 400);
            else if (kind == SkillKind.Souls) At("wail", from, 1, 1, 400);
            return;
        }
        if (e.Type == SimEventType.SkillOver)
        {
            if (kind == SkillKind.Whirlpool) At("surf", at, 1.2f, 0.8f);
            else if (kind == SkillKind.Bone) At("bark", from, 0.7f, 1.5f);
            else At("giga", from, 0.8f, 0.8f);
            return;
        }
        (string name, float volume, float pitch) = kind switch
        {
            SkillKind.Wave => ("surf", 1.3f, 0.75f), SkillKind.Bubbles => ("bubble", 1, 1), SkillKind.Whirlpool => ("whirl", 1.1f, 1), SkillKind.Pop => ("bubble_pop", 1.3f, 0.6f),
            SkillKind.Fetch => ("burrow", 1.2f, 1.2f), SkillKind.Bark => ("bark", 1.3f, 1), SkillKind.Dig => ("boom", 1.2f, 0.8f), SkillKind.Bone => ("heal", 1.2f, 0.8f),
            SkillKind.Sweep => ("sword", 1.3f, 0.5f), SkillKind.Deadline => ("chime", 1.2f, 0.7f), SkillKind.Souls => ("curse", 0.9f, 1.2f), SkillKind.Exam => ("boom_big", 1, 1.1f),
            SkillKind.Breath => ("flame", 1.4f, 0.7f), SkillKind.Feathers => ("fireball", 1, 1.1f), SkillKind.Updraft => ("gust", 1.3f, 1), SkillKind.Egg => ("fireball_big", 1.2f, 0.8f),
            SkillKind.Ink => ("splat", 1.3f, 0.7f), SkillKind.Call => ("giga", 1, 0.7f), _ => ("tentacle", 1.1f, 0.8f),
        };
        At(name, at, volume, pitch, 70);
        if (kind == SkillKind.Egg) At("crack", at, 1.2f);
        else if (kind == SkillKind.Pop) At("surf", at, 0.9f, 1.1f);
        else if (kind is SkillKind.Arms or SkillKind.Ring or SkillKind.Call) At("whirl", at, 0.8f, 0.6f);   // the gates
    }

    private void Pet(Main m, SimEvent e, Vector3 at)
    {
        if (e.Type is SimEventType.SkillNear or SimEventType.SkillHit or SimEventType.SkillOver) { Skill(m, e, at); return; }
        bool giant = e.Type is not (SimEventType.Revived or SimEventType.Finished) && m.Data.Pets.Kinds[e.What].Giant;
        switch (e.Type)
        {
            case SimEventType.PetCame: At("poof_big", at, 0.9f, giant ? 0.65f : 1.2f); break;
            case SimEventType.PetLeft: case SimEventType.GiftLost: At("poof", at, 0.7f, 1.1f); break;
            case SimEventType.PetBeaten: At("poof_big", at, 1.1f, giant ? 0.75f : 1.1f); At("roll", at, 0.7f); break;
            case SimEventType.GiftTaken: At("cleanse", at, 1.1f, giant ? 0.85f : 1.1f); break;
            case SimEventType.Called: At("giga", at, 1, 0.7f); At("whirl", at, 1, 0.55f); break;
            case SimEventType.Revived: At("flame", m.World.At(e.From), 0.7f, 0.9f, 120); At("merge", at, 0.5f, 1.2f, 250); break;
            case SimEventType.Finished: At("sword", at, 0.6f, 1.35f, 90); break;
        }
    }

    private void Attack(SimEvent e, Vector3 at)
    {
        (string name, float volume, float pitch) = e.Def.Id switch
        {
            "ruffian" => ("bite", 1, 1), "living_page" => ("bite", 0.8f, 1.4f), "novelite" => ("bite", 0.8f, 0.8f), "otomo_worker" => ("tool", 1, 1),
            "novelknight" => ("heavy", 1, 1), "jailbird_warden" => ("feather", 0.6f, 0.6f),
            "pebble" => ("gem", 1, 1), "pebble_spike" => ("spikes", 1, 1), "jailbird" => ("feather", 1, 1), "jailbird_storm" => ("zap", 0.9f, 1),
            "jailbird_chick" => ("boom", 0.8f, 1.35f), "grem_mine" => ("boom", 1, 1), "otomo_corrupt" => ("boom_big", 1, 1),
            "otomo_marine" => ("rifle", 0.9f, 1), "otomo_ghost" => ("ghost_rifle", 1, 1), "otomo_hellbat" => ("flame", 0.9f, 1), "grem" => ("grenade", 0.9f, 1),
            "rosarian" => ("fireball", 1, 1), "rosarian_siege" => ("fireball_big", 1.1f, 1), "grem_mech" => e.Air ? ("rocket", 0.8f, 1.1f) : ("autogun", 1, 0.85f),
            "chattini_wraith" => ("laser", 0.9f, 1), "chattini_valkyrie" => ("rocket", 1, 1), "chattini_cruiser" => ("big_laser", 1, 1),
            "adv_sunken" => ("tentacle", 1, 1), "adv_spore" => ("spore", 1, 1), "jus_turret" => ("firework", 1, 1),
            "sapling" => ("seed", 1, 1), "brat" => ("sword", 1, 1), "kronie" => ("orb", 1, 1), "hooman" => ("stab", 1, 1), "irystocrat_seraph" => ("sing", 1, 1), "bun" => ("bun", 1, 1),
            "brat_pilot" => e.Air ? ("cheese", 1, 1) : ("laser", 0.8f, 1.15f), "brat_dicer" => ("dice", 0.9f, 1), "sanallite_pup" => ("comet", 0.8f, 1), "kronie_timekeeper" => ("chime", 1, 1), "pro_cannon" => ("sunbeam", 1, 1),
            "ancient_arm" or "pet_big_arm" => ("tentacle", 1.1f, 0.75f), "pet_takodachi" => ("tentacle", 1.1f, 0.85f), "pet_bloop" => ("surf", 1.1f, 1), "pet_bubba" => ("bite", 1.2f, 0.6f), "pet_kotori" or "pet_kotori_air" => ("fireball_big", 1, 0.9f), "pet_death_sensei" => ("sword", 1.1f, 0.6f),
            "pet_ghost" => ("curse", 0.5f, 1.5f),
            "pet_geow" => ("gem", 0.9f, 1.1f), "pet_hootsie" => ("feather", 1, 0.9f), "pet_nemu" => ("orb", 0.8f, 0.8f), "pet_popo" or "pet_yorick" => ("stab", 0.9f, e.Def.Id == "pet_popo" ? 1.15f : 0.85f), "pet_immergold" => ("chime", 0.9f, 1.2f),
            "pet_boros" or "pet_shadow" => ("bite", 0.9f, 0.85f), "pet_squeaks" or "pet_bloom_gloom" or "pet_pero" => ("bite", 0.8f, 1.35f),
            _ => ("bite", 0.8f, 1f),
        };
        At(name, at, volume, pitch);
    }

    private void Death(EntityDef d, Vector3 at)
    {
        if (d.IsMine || d.IsMissile || d.IsShot) return;
        if (d.Id == "pet_bubble") { At("bubble_pop", at); return; }
        if (d.Id is "pet_arm" or "pet_big_arm") { At("splat", at, 0.9f, 0.9f); return; }
        if (d.Kind == EntityKind.Building) At(d.Faction switch { 0 => "crumble", 1 => "boom_big", _ => "shatter" }, at, 1.1f);
        else if (d.Id is "chattini_cruiser" or "sanallite_big") At("boom_big", at, 1, 1.15f);
        else if (d.IsLaunched) At("poof", at, 0.6f, 1.35f);
        else if ((d.Tags & Tags.Mechanical) != 0 && !d.IsWorker) At("boom", at, 0.9f);
        else At(d.SupplyHalves >= 6 ? "poof_big" : "poof", at, 0.9f, d.Faction == 0 ? 0.92f : 1.08f);
    }

    private void Cast(AbilityDef a, SimEvent e, Vector3 at)
    {
        switch (a.Kind)
        {
            case AbilityKind.Burrow: At("burrow", at, 0.8f); break;
            case AbilityKind.Siege: At("lock_gears", at); break;
            case AbilityKind.Stim: At("drink", at, 0.9f, 1, 120); break;
            case AbilityKind.Cloak: At("cloak", at); break;
            case AbilityKind.Parasite: if (e.Owner == main.Human || main.Demo) At("bug", at); break;   // a spy is not announced
            case AbilityKind.Broodling: At("pages", at); break;
            case AbilityKind.Ensnare: At("splat", at); break;
            case AbilityKind.Swarm: At("splat", at, 1.1f, 0.7f); break;
            case AbilityKind.Plague: At("splat", at); At("curse", at); break;
            case AbilityKind.Infest: At("corrupt", at); break;
            case AbilityKind.Consume: At("splat", at, 0.8f, 1.4f); break;
            case AbilityKind.Restore: At("cleanse", at); break;
            case AbilityKind.Blind: At("flash", at); break;
            case AbilityKind.Lockdown: At("impound", at); break;
            case AbilityKind.Matrix: At("shield", at); break;
            case AbilityKind.Emp: At("zap", at, 1.2f, 0.75f); break;
            case AbilityKind.Irradiate: At("toxic", at); break;
            case AbilityKind.Yamato: At("giga", at, 1.1f); break;
            case AbilityKind.Scan: At("light", at); break;
            case AbilityKind.Mine: At("mine", at); break;
            case AbilityKind.Storm: At("storm", at, 1.1f); break;
            case AbilityKind.Hallucinate: At("mirror", at); break;
            case AbilityKind.Merge: At("merge", at); break;
            case AbilityKind.Feedback: At("backfire", at, 1.1f); break;
            case AbilityKind.MindControl: At("stare", at, 1.1f); break;
            case AbilityKind.Maelstrom: At("lullaby", at, 1.1f); break;
            case AbilityKind.Web: At("roll", at, 1.1f); break;
            case AbilityKind.Recall: At("rewind", at, 1.1f); break;
            case AbilityKind.Stasis: At("timestop", at, 1.1f); break;
            case AbilityKind.Recharge: At("refill", at); break;
        }
    }
}
