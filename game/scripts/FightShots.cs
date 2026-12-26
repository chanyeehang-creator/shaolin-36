using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The visual update's pictures ("-- --fight-shots &lt;folder&gt; [scenes...] [--res WxH]", scripts\fight-shots.bat;
/// docs/visual-update-plan.md). Each scene is the real arena (a fresh one, seed 1) played by a script, held still at a set
/// moment and filmed offscreen at 1920 × 1080 (or --res), HUD and all. Run with --fixed-fps 60 so screen-time effects (the
/// camera shake, sparks) land the same every time.
///
/// For scripts/frame_check.py each scene also writes, into &lt;folder&gt;/_check: the frame without the HUD (.nohud), the world
/// alone (.world: no HUD), the room alone (.room: no fighters or labels either), a mask (.mask: the player red, the opponent yellow, the floor green, the rest of
/// the world blue, the background and the HUD black), the frame with the signals hidden (.nosignal,
/// <see cref="Brand.SignalGroup"/>), and a JSON note. A developer tool: its own mask colours are not brand colours.
/// </summary>
public partial class FightShots : Node
{
    private readonly Func<Arena> _makeArena;
    private readonly string _folder;
    private readonly HashSet<string> _only;
    private readonly Vector2I _size;
    private readonly bool _checks;
    private SubViewport _view = null!;

    private static readonly Color PlayerMask = new(1, 0, 0), OpponentMask = new(1, 1, 0), FloorMask = new(0, 1, 0),
        WorldMask = new(0, 0, 1), NothingMask = new(0, 0, 0);

    /// <summary>How far apart the fighters stand in the wind-up and line-up scenes: about where a strike starts (centimetres).</summary>
    private const int StrikingDistanceCm = 150;

    private sealed class Scene
    {
        public string Name = "";
        public string Note = "";
        /// <summary>A frame of the fight or roaming (the black-share rule applies), not a menu.</summary>
        public bool Gameplay = true;
        public Action<Arena> Setup = _ => { };
        /// <summary>Both fighters' input each tick (null: nobody presses anything).</summary>
        public Func<Duel, ShotInput>? Script;
        /// <summary>Film on the first frame this is true (the frame count is the frames since the scene started).</summary>
        public Func<Arena, int, bool> FilmWhen = (_, frames) => frames >= 60;
        /// <summary>Done just before filming (opening the pause menu).</summary>
        public Action<Arena>? BeforeFilm;
        public int MaxFrames = 900;
        /// <summary>Filmed only when asked for by name.</summary>
        public bool Extra;
        /// <summary>The enemy type in a line-up, whose black and white are weighed against yours (frame_check.py); "" otherwise.</summary>
        public string LineUp = "";
        /// <summary>The fighters' contour is measured in this one (frame_check.py).</summary>
        public bool MeasureLines;
    }

    public FightShots(Func<Arena> makeArena, string folder, IEnumerable<string> only, Vector2I size, bool checks = true)
    {
        _checks = checks;
        _makeArena = makeArena;
        _folder = folder;
        _only = new HashSet<string>(only);
        _size = size;
    }

    /// <summary>
    /// What the picture costs as the camera comes nearer (Chan, 2026-12-26: the fight camera; a 60th of a second is 16.7 ms): the
    /// GPU time of a frame against the boss in the Buddha hall, from today's camera, behind the shoulder, beside the two, and close.
    /// </summary>
    private static Scene CameraCost()
    {
        const int settle = 20, count = 80;
        int n = -30;
        var sums = new double[4];
        int View() => Mathf.Clamp(n / (settle + count), 0, 3);
        return new Scene
        {
            Name = "perf_camera", Extra = true, Note = "the GPU cost of a frame from four cameras, nearer and nearer", MaxFrames = 1200,
            Setup = a =>
            {
                a.ShotPractice("master");
                a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, big: true);
                a.ShotStand((-55, 0), (55, 0));
                a.ShotView = (me, them, forward, right) =>
                {
                    var up = Vector3.Up;
                    var mid = (me + them) / 2;
                    return View() switch
                    {
                        0 => (me - forward * 4.4f + right * 2.2f + up * 3.5f, them + up * 0.9f, 55f),
                        1 => (mid - forward * 2.6f + right * 1.2f + up * 1.65f, mid + up, 48f),
                        2 => (mid + right * 3f + up * 1.1f, mid + up, 45f),
                        _ => (them - forward * 0.55f + right * 1.25f + up * 1.35f, them - forward * 0.2f + up * 1.25f, 50f),
                    };
                };
                RenderingServer.ViewportSetMeasureRenderTime(a.GetViewport().GetViewportRid(), true);
            },
            FilmWhen = (a, _) =>
            {
                if (n >= 0 && n % (settle + count) >= settle)
                    sums[View()] += RenderingServer.ViewportGetMeasuredRenderTimeGpu(a.GetViewport().GetViewportRid());
                if (++n < 4 * (settle + count)) return false;
                GD.Print("perf_camera: GPU ms a frame: " + string.Join(", ",
                    new[] { "now", "shoulder", "side", "close" }.Select((v, i) => $"{v} {sums[i] / count:0.00}")));
                return true;
            },
        };
    }

    /// <summary>
    /// The gauges through three chambers (Chan, 2026-12-22: they stay up and are never wrong): fight, take damage, gain Qi, win,
    /// practise in the cleared chamber, door, card, next fight. Every frame drawn is checked against the true values; a wrong one
    /// is printed as an error. The picture is the third fight's first moment. By name only.
    /// </summary>
    private static Scene GaugeFlow()
    {
        int step = 0, wait = 0, duel = -1, checkedFrames = 0, faults = 0;
        Arena? on = null;
        void Check()
        {
            if (on == null) return;
            if (!IsInstanceValid(on) || on.IsQueuedForDeletion())
            {
                on = null;
                RenderingServer.FramePostDraw -= Check;
                return;
            }
            bool began = on.ShotDuelNumber != duel;
            duel = on.ShotDuelNumber;
            checkedFrames++;
            var fault = on.ShotGaugeFault(began);
            if (fault.Length > 0 && faults++ < 10) GD.PushError($"gauge_flow: frame {checkedFrames} (step {step}{(began ? ", a new duel's first" : "")}): {fault}");
        }
        return new Scene
        {
            Name = "gauge_flow", Note = "the gauges, checked on every frame through three chambers", Extra = true, MaxFrames = 3000,
            Setup = a =>
            {
                a.ShotRun();
                on = a;
                RenderingServer.FramePostDraw += Check;
            },
            FilmWhen = (a, _) =>
            {
                if (wait > 0)
                {
                    wait--;
                    return false;
                }
                // (each fight: hurt, a little Qi, won; each cleared chamber: Qi spent and HP changed in practice, then the door)
                if (!a.ShotRunFighting)
                {
                    if (a.ShotRunPhase == Shaolin36.Core.Runs.RunPhase.Roam && step % 4 != 3)
                    {
                        step += 3 - step % 4;
                        a.ShotDuel.One.LoseQi(10);
                        a.ShotDuel.One.TakeHit(5, 0);
                        wait = 30;
                        return false;
                    }
                    a.ShotRunOn(Shaolin36.Core.Runs.DoorKind.Strength);
                    wait = 12;
                    if (a.ShotRunFighting)
                    {
                        step = (step / 4 + 1) * 4;
                        wait = 40;
                    }
                    return false;
                }
                switch (step % 4)
                {
                    case 0 when a.ShotRunChamber >= 3:
                        GD.Print($"gauge_flow: {checkedFrames} frames checked, {faults} wrong; the run at {a.ShotRunStats.hp} HP, {a.ShotRunStats.qi / 10f:0.#} Qi");
                        return true;
                    case 0:
                        a.ShotDuel.One.TakeHit(17, 0);
                        a.ShotDuel.One.GainQi(23);
                        wait = 40;
                        break;
                    case 1:
                        a.ShotRunOn();   // the winning blow
                        wait = 40;
                        break;
                    default:
                        a.ShotRunOn();   // out of the fight
                        wait = 12;
                        return false;
                }
                step++;
                return false;
            },
        };
    }

    // Every enemy model and a brain that wears it.
    private static readonly (string Type, string Brain)[] Types =
        { ("easy", "novice"), ("thin", "thin"), ("medium", "monk"), ("skillful", "skillful"), ("boss", "master") };

    private static readonly (string View, float Degrees)[] HeroViews = { ("ahead", 0f), ("quarter", 40f), ("left", 90f), ("right", -90f), ("behind", 180f) };

    // His kicks and lowest stances, each on its own button.
    private static readonly string[] HeroMoves =
    {
        "luohan_quan_1", "luohan_quan_4", "saotang_tui_1", "huxing_quan_1", "hexing_quan_1", "hexing_quan_2", "qinggong_dash", "tiesha_zhang",
        "fengxue", "zongyun_ti",
    };

    private static IEnumerable<Scene> Scenes()
    {
        // The practice arena against the monk (武僧, the medium enemy model): both standing at the fight's start.
        yield return new Scene
        {
            Name = "fight_stance", Note = "practice arena against the monk, both in the stance, the camera settled",
            Setup = a => a.ShotPractice("monk"),
        };
        // You from the front, at the fight's own size (Chan, 2026-12-21: the eyes, brows and mouth must still read there).
        yield return new Scene
        {
            Name = "hero_front", Note = "you from the front, as far from the camera as in a fight",
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotFromAhead = true;
            },
        };
        // The wind-ups half way through, at striking distance, by the monk. The body is the only warning there is (Chan, 2026-12-20: no
        // rings, colours or signs), so each must read by its own shape. By name only: the same on the first frame (_start) and
        // the last before the hit (_end), and by the other two enemy types (_novice, _master).
        foreach (var (kind, slot, put, qi, what) in new (string, Slot, string?, int?, string)[]
        {
            ("light", Slot.Square, null, null, "罗汉拳 1"), ("medium", Slot.Circle, null, null, "打穴冲指"), ("heavy", Slot.Triangle, null, null, "铁砂掌"),
            ("energy", Slot.Triangle, "shihou_gong", 100, "狮吼功"), ("grab", Slot.R2, null, null, "小擒拿手"),
        })
            foreach (var (when, from, brain, who) in new[]
            {
                ("", 500, "monk", "monk"), ("_start", 1, "monk", "monk"), ("_end", 1000, "monk", "monk"), ("_novice", 500, "novice", "novice"), ("_master", 500, "master", "master"),
                ("_thin", 500, "thin", "thin mob"), ("_skillful", 500, "skillful", "skillful enemy"),
            })
            {
                bool pressed = false;
                yield return new Scene
                {
                    Name = $"windup_{kind}{when}", Extra = when != "",
                    Note = $"the {who} winding up {what}, read from the body alone",
                    Setup = a =>
                    {
                        a.ShotFoeQi = qi;
                        if (when == "_skillful") a.ShotFoeTier = "skillful";
                        a.ShotPractice(brain, null, put == null ? null : (slot, put));
                    },
                    Script = d =>
                    {
                        if (d.DistanceCm > StrikingDistanceCm) return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
                        if (pressed || !d.One.CanAct) return ShotInput.None;
                        pressed = true;
                        return new ShotInput(SlotInput.None, MoveInput.None, SlotInput.Press(slot), MoveInput.None);
                    },
                    FilmWhen = (a, _) => a.ShotDuel.Two.State == FighterState.Startup && WindUpCues.Progress(a.ShotDuel.Two) >= from,
                };
            }
        // You walk in and land 罗汉拳 1: the first frame of its hit-stop freeze.
        yield return new Scene
        {
            Name = "fight_hit", Note = "you walk in and land 罗汉拳 1 on the monk: the first frozen frame of the hit-stop",
            Setup = a => a.ShotPractice("monk"),
            Script = WalkInAndPress(Slot.Square),
            FilmWhen = (a, _) => a.ShotClock.IsFrozen && a.ShotDuel.Hits.Any(h => h.Attacker == Side.One && h.Landed),
        };
        // The largest ordinary ink mark.
        yield return new Scene
        {
            Name = "ink_heavy", Note = "a heavy hit's ink on its frozen frame, against the novice",
            Setup = a => a.ShotPractice("novice"),
            Script = WalkInAndPress(Slot.Triangle),
            FilmWhen = (a, _) => a.ShotClock.IsFrozen && a.ShotDuel.Hits.Any(h => h.Attacker == Side.One && h.Landed),
        };
        // The other two enemy models, as fight_stance.
        yield return new Scene
        {
            Name = "fight_easy", Note = "practice arena against the novice (弟子, the easy enemy model), both in the stance",
            Setup = a => a.ShotPractice("novice"),
        };
        yield return new Scene
        {
            Name = "fight_boss", Note = "practice arena against the master (方丈, the mini boss's and boss's model), both in the stance",
            Setup = a => a.ShotPractice("master"),
        };
        // A full 纵云梯 (the button held), near its top: the shadow small under you.
        yield return new Scene
        {
            Name = "fight_jump", Note = "you at the top of a full 纵云梯: the shadow shrinks as you rise",
            Setup = a => a.ShotPractice("monk", (Slot.Cross, "zongyun_ti")),
            Script = d => d.Tick < 30 ? ShotInput.None
                : new ShotInput(new SlotInput(d.Tick == 30 ? Bit(Slot.Cross) : (byte)0, Bit(Slot.Cross)), MoveInput.None, SlotInput.None, MoveInput.None),
            FilmWhen = Falling(),
        };
        // A charged 扫堂腿 (the button held) takes the monk's legs: the shadow stretches under the lying body.
        yield return new Scene
        {
            Name = "fight_down", Note = "the monk lying knocked down by your charged 扫堂腿: the shadow lies under the whole body",
            Setup = a => a.ShotPractice("monk", (Slot.Square, "saotang_tui_1")),
            Script = WalkInAndPress(Slot.Square, hold: true),
            FilmWhen = (a, _) => a.ShotDuel.Two.State == FighterState.KnockedDown && a.ShotDuel.Two.DownFrame >= 30,
        };
        // The line-up (Chan, Q3): you beside each enemy type at striking distance, side on (lineup_) and from the fight's own camera
        // (lineup_..._play), so frame_check.py can weigh black against white on each.
        foreach (var (type, brain, who) in new[] { ("easy", "novice", "the novice (弟子)"), ("medium", "monk", "the monk (武僧)"), ("boss", "master", "the master (方丈)"),
                     ("thin", "thin", "the thin mob"), ("skillful", "skillful", "the skillful enemy") })
            foreach (bool side in new[] { true, false })
                yield return new Scene
                {
                    Name = $"lineup_{type}" + (side ? "" : "_play"), LineUp = type,
                    Note = $"you beside {who} at striking distance, " + (side ? "side on" : "from the fight's camera"),
                    Setup = a =>
                    {
                        a.ShotSideOn = side;
                        if (type == "skillful") a.ShotFoeTier = type;
                        a.ShotPractice(brain);
                        if (side) a.ShotPlainFloor();
                    },
                    Script = d => d.DistanceCm > StrikingDistanceCm ? new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None) : ShotInput.None,
                    FilmWhen = StoodStill(90),
                };
        // Each enemy type alone, near, from each side and the face, to check their drawing. By name only.
        foreach (var (type, brain) in new[] { ("easy", "novice"), ("medium", "monk"), ("boss", "master"), ("thin", "thin"), ("skillful", "skillful") })
            foreach (var (view, degrees, off, high) in new[]
            {
                ("front", 0f, 2.2f, 0.95f), ("quarter", 40f, 2.2f, 0.95f), ("left", 90f, 2.2f, 0.95f), ("right", -90f, 2.2f, 0.95f), ("back", 180f, 2.2f, 0.95f),
                ("face", 20f, 0.8f, 1.5f),
            })
                yield return new Scene
                {
                    Name = $"close_{type}_{view}", Extra = true, Note = $"the {brain} alone, near: {view}",
                    Setup = a =>
                    {
                        a.ShotRoundFoe = (degrees, off, high);
                        if (type == "skillful") a.ShotFoeTier = type;
                        a.ShotPractice(brain);
                        a.ShotPlainFloor();
                    },
                    FilmWhen = (_, frames) => frames >= 25,
                };
        yield return CameraCost();
        // The enemies' own attacks (Chan, 2026-12-25) from the fight's camera: the end of the wind-up and the hit. By name only.
        foreach (var (type, brain, move) in new[]
        {
            ("easy", "novice", "npc_punch"), ("easy", "novice", "npc_headbutt"), ("easy", "novice", "npc_hook"), ("easy", "novice", "npc_knee"),
            ("thin", "thin", "npc_low_kick"), ("thin", "thin", "npc_chop"), ("thin", "thin", "npc_kick"),
            ("medium", "monk", "npc_hammer"), ("medium", "monk", "npc_shoulder"), ("medium", "monk", "npc_headbutt"),
            ("skillful", "skillful", "npc_palm"), ("skillful", "skillful", "npc_chop"),
        })
            foreach (bool hit in new[] { false, true })
                yield return new Scene
                {
                    Name = $"{type}_{move}_" + (hit ? "hit" : "tell"), Extra = true, Note = $"the {brain}'s {move}: " + (hit ? "the hit" : "the wind-up"),
                    Setup = a =>
                    {
                        if (type == "skillful") a.ShotFoeTier = type;
                        a.ShotPractice(brain, foePut: (Slot.Square, move));
                    },
                    Script = d => d.DistanceCm > 100 ? new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None)
                        : new ShotInput(SlotInput.None, MoveInput.None, d.Tick % 90 == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None),
                    FilmWhen = (a, _) => a.ShotDuel.Two.Technique?.Id == move && (hit ? a.ShotDuel.Two.State == FighterState.Active
                        : a.ShotDuel.Two.State == FighterState.Startup && a.ShotDuel.Two.MoveFrame >= a.ShotDuel.Two.Technique.StartupFrames - 3),
                };
        // Each enemy type's own idle stance (poses.csv "stance.<type>"), whole and near. By name only.
        foreach (var (type, brain) in new[] { ("easy", "novice"), ("medium", "monk"), ("boss", "master"), ("thin", "thin"), ("skillful", "skillful") })
                foreach (var (view, degrees, off, high) in new[] { ("front", 25f, 2.4f, 0.95f), ("side", 90f, 2.4f, 0.95f), ("back", 155f, 2.4f, 0.95f), ("near", 25f, 1.1f, 1.25f), ("nearside", -60f, 1.1f, 1.25f) })
                    yield return new Scene
                    {
                        Name = $"stance_{type}_{view}", Extra = true, Note = $"the {brain}'s idle stance: {view}",
                        Setup = a =>
                        {
                            a.ShotRoundFoe = (degrees, off, high);
                            a.ShotFoeTier = type;
                            a.ShotPractice(brain);
                            a.ShotPlainFloor();
                        },
                        FilmWhen = (_, frames) => frames >= 25,
                    };
        // A move of yours in each enemy's hands, and in yours (Chan, 2026-12-26: hands that meet on you meet on them): 佛心法's prayer. By name only.
        foreach (var (type, brain) in Types.Append(("hero", "dummy")))
            foreach (var (view, degrees) in new[] { ("front", 20f), ("side", 80f) })
            {
                bool hero = type == "hero";
                yield return new Scene
                {
                    Name = $"prayer_{type}_{view}", Extra = true, Note = $"佛心法 by {type}: {view}",
                    Setup = a =>
                    {
                        if (hero) a.ShotRoundMe = (degrees, 1.0f, 1.25f);
                        else
                        {
                            a.ShotRoundFoe = (degrees, 1.0f, 1.25f);
                            a.ShotFoeTier = type;
                        }
                        a.ShotPractice(hero ? "dummy" : brain, foePut: (Slot.Square, "xianliao_shu"));
                        if (hero) a.ShotDuel.One.Loadout.Assign(Slot.Square, a.ShotDuel.One.Loadout.Book!.Find("xianliao_shu"));
                        foreach (var f in new[] { a.ShotDuel.One, a.ShotDuel.Two })
                        {
                            f.TakeHit(20, 0);
                            f.GainQi(60);
                        }
                        a.ShotPlainFloor();
                    },
                    Script = d => new ShotInput(hero && d.Tick == 5 ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None,
                        !hero && d.Tick == 5 ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None),
                    FilmWhen = (a, _) => (hero ? a.ShotDuel.One : a.ShotDuel.Two) is { State: FighterState.Active, MoveFrame: 70 },
                };
            }
        // Your moves in the enemies' hands, near: the end of the wind-up and the strike. By name only: theirs_<type>_<move>_<windup|strike>.
        foreach (var (type, brain) in Types)
            foreach (var id in new[] { "luohan_quan_1", "tiesha_zhang", "huxing_quan_1", "fengxue", "yijinjing", "shihou_gong", "timed_parry", "qinna_shou" })
                foreach (bool strike in new[] { false, true })
                    yield return new Scene
                    {
                        Name = $"theirs_{type}_{id}_" + (strike ? "strike" : "windup"), Extra = true, Note = $"{id} by the {brain}",
                        Setup = a =>
                        {
                            a.ShotRoundFoe = (45f, 1.7f, 1.15f);
                            a.ShotFoeTier = type;
                            a.ShotPractice(brain, foePut: (Slot.Square, id));
                            a.ShotDuel.Two.GainQi(60);
                            a.ShotPlainFloor();
                        },
                        Script = d => new ShotInput(SlotInput.None, MoveInput.None, d.Tick == 5 ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None),
                        FilmWhen = (a, _) => a.ShotDuel.Two.Technique is { } t && a.ShotDuel.Two.MoveFrame == (strike ? t.StartupFrames : t.StartupFrames * 2 / 3),
                    };
        // Dizzy, the hand on the brow, the head turned each way, on each enemy. By name only.
        foreach (var (type, brain) in Types)
            foreach (var (view, degrees, left) in new[] { ("front", 20f, 100), ("side", -70f, 100), ("turned", 20f, 116) })
                yield return new Scene
                {
                    Name = $"dizzy_{type}_{view}", Extra = true, Note = $"the {brain} dizzy: {view}",
                    Setup = a =>
                    {
                        a.ShotRoundFoe = (degrees, 1.5f, 1.15f);
                        a.ShotFoeTier = type;
                        a.ShotPractice(brain);
                        a.ShotDuel.Two.TakeStunDamage(a.ShotDuel.Two.MaxStunGauge);
                        a.ShotPlainFloor();
                    },
                    FilmWhen = (a, _) => a.ShotDuel.Two.DizzyFramesLeft == left,
                };
        // The blow that breaks the stun gauge, from the side, through its reel. By name only.
        foreach (var (type, brain) in Types)
            foreach (int at in new[] { 0, 3, 6, 10, 14, 20, 26, 32, 38 })
                yield return new Scene
                {
                    Name = $"break_{type}_{at:00}", Extra = true, Note = $"the {brain}'s stun gauge broken, {at} frames on",
                    Setup = a =>
                    {
                        a.ShotRoundFoe = (75f, 2.4f, 0.95f);
                        a.ShotFoeTier = type;
                        a.ShotPractice(brain);
                        a.ShotDuel.Two.TakeStunDamage(a.ShotDuel.Two.MaxStunGauge - 1);
                        a.ShotStand((-50, 0), (50, 0));
                        a.ShotPlainFloor();
                    },
                    Script = d => new ShotInput(d.Tick % 60 == 2 ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None, SlotInput.None, MoveInput.None),
                    FilmWhen = (a, _) => a.ShotDuel.Two.StunBreakFrame == at,
                };
        // You alone, near, from each side: his drawing (scripts/hero_sheets.py). By name only.
        foreach (var (view, degrees) in HeroViews)
            yield return new Scene
            {
                Name = $"hero_{view}", Extra = true, Note = $"the hero alone, near: {view}",
                Setup = a =>
                {
                    a.ShotRoundMe = (degrees, 2.3f, 0.95f);
                    a.ShotPractice("dummy");
                    a.ShotPlainFloor();
                },
                FilmWhen = (_, frames) => frames >= 40,
            };
        // His face, nearer still. By name only.
        foreach (var (view, degrees) in new[] { ("ahead", 0f), ("quarter", 40f), ("otherquarter", -40f), ("left", 90f), ("behind", 180f) })
            yield return new Scene
            {
                Name = $"face_{view}", Extra = true, Note = $"the hero's face, near: {view}",
                Setup = a =>
                {
                    a.ShotRoundMe = (degrees, 0.75f, 1.52f);
                    a.ShotPractice("dummy");
                    a.ShotPlainFloor();
                },
                FilmWhen = (_, frames) => frames >= 40,
            };
        // The same in his moves, on the strike's first frame or part way through the wind-up: his lines must hold in every kick
        // and low stance. By name only: hero_<move>_<windup|strike>_<view>.
        foreach (var id in HeroMoves)
            foreach (var when in new[] { "windup", "strike" })
                foreach (var (view, degrees) in HeroViews)
                {
                    bool pressed = false;
                    yield return new Scene
                    {
                        Name = $"hero_{id}_{when}_{view}", Extra = true, Note = $"the hero alone in {id}, {when}: {view}",
                        Setup = a =>
                        {
                            a.ShotRoundMe = (degrees, 2.6f, 0.9f);
                            a.ShotPractice("dummy", (Slot.Square, id));
                            a.ShotPlainFloor();
                        },
                        Script = d =>
                        {
                            if (pressed || d.Tick < 40 || !d.One.CanAct) return ShotInput.None;
                            pressed = true;
                            return new ShotInput(SlotInput.Press(Slot.Square), MoveInput.None, SlotInput.None, MoveInput.None);
                        },
                        FilmWhen = (a, _) => when == "windup"
                            ? a.ShotDuel.One.State == FighterState.Startup && WindUpCues.Progress(a.ShotDuel.One) >= 600
                            : a.ShotDuel.One.State == FighterState.Active,
                    };
                }
        // The plain floor (F6).
        yield return new Scene
        {
            Name = "plain_floor", Note = "the plain practice floor (F6)",
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotPlainFloor();
            },
        };
        // The line at three distances, on the plain floor with no shadows, so frame_check.py can measure it: near, the fight's start, far.
        foreach (var (name, cm, walk) in new[] { ("line_near", 120, MoveInput.WalkForward), ("line_middle", 300, MoveInput.None), ("line_far", 600, MoveInput.WalkBack) })
            yield return new Scene
            {
                Name = name, Note = $"the fighters' contour with the monk {cm / 100.0:0.0} m from you, measured by frame_check.py", MeasureLines = true,
                Setup = a =>
                {
                    a.ShotPractice("monk");
                    a.ShotPlainFloor();
                    a.ShotNoShadows();
                },
                Script = d => (walk.Forward > 0 ? d.DistanceCm > cm : walk.Forward < 0 && d.DistanceCm < cm)
                    ? new ShotInput(SlotInput.None, walk, SlotInput.None, MoveInput.None) : ShotInput.None,
                // (there, and stood still long enough for the camera to settle)
                FilmWhen = StoodStill(90),
            };
        // The pause menu over the practice fight.
        yield return new Scene
        {
            Name = "pause", Note = "the pause menu over the practice fight", Gameplay = false,
            Setup = a => a.ShotPractice("monk"),
            BeforeFilm = a => a.ShotPause(true),
        };
        // The demo run's first screen: choosing a scroll.
        yield return new Scene
        {
            Name = "run_choose", Note = "the demo run's first screen: choose a scroll", Gameplay = false,
            Setup = a => a.ShotRun(), FilmWhen = (_, frames) => frames >= 10,
        };
        // The menus (phase 8a): the title, the confirm step, choosing a button, the chamber card, the run's pause, a reward.
        yield return new Scene
        {
            Name = "title", Note = "the title as the game first opens: the hero on the Ink page, New Run and Quit", Gameplay = false,
            Setup = a => a.ShotTitle(firstLaunch: true), FilmWhen = (_, frames) => frames >= 20,
        };
        yield return new Scene
        {
            Name = "run_confirm", Note = "the first scroll's confirm step", Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunRow(1, ask: true);
            },
            FilmWhen = (_, frames) => frames >= 10,
        };
        yield return new Scene
        {
            Name = "run_place", Note = "the first technique: choose a button", Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
            },
            FilmWhen = (_, frames) => frames >= 10,
        };
        yield return new Scene
        {
            Name = "run_card", Note = "the chamber card before chamber 1's fight", Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
            },
            FilmWhen = (_, frames) => frames >= 20,
        };
        yield return new Scene
        {
            Name = "run_pause", Note = "the run's pause in chamber 1's fight, browsing your buttons", Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
                a.ShotRunPress(Slot.Square);
            },
            BeforeFilm = a => a.ShotRunPause(1, list: 0),
        };
        // The command list (Chan, 2026-12-23): the longest lists, and the finisher 虎形拳 and 鹤形拳 share.
        foreach (var (name, at) in new[] { ("run_commands_tiger", 0), ("run_commands_luohan", 1), ("run_commands_crane", 2) })
            yield return new Scene
            {
                Name = name, Note = "the pause's command list", Gameplay = false, Extra = true,
                Setup = a =>
                {
                    a.ShotRun();
                    a.ShotRunPress(null);
                    a.ShotRunPress(Slot.Square);
                    a.ShotGoThrough(0);
                    a.ShotRunPress(Slot.Square);
                },
                BeforeFilm = a =>
                {
                    a.ShotLearn(Slot.Square, "huxing_quan_1", "BBBB");
                    a.ShotLearn(Slot.Triangle, "luohan_quan_1", "BBBA");
                    a.ShotLearn(Slot.Circle, "hexing_quan_1");
                    a.ShotRunPause(1, list: Array.IndexOf(Slots.All, at == 0 ? Slot.Square : at == 1 ? Slot.Triangle : Slot.Circle));
                },
            };
        yield return new Scene
        {
            Name = "run_abandon", Note = "the run's pause: abandoning, its confirm step", Gameplay = false, Extra = true,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
                a.ShotRunPress(Slot.Square);
            },
            BeforeFilm = a => a.ShotRunPause(3, ask: true),
        };
        // Chamber 1 won (its new technique onto △), then the next door's fight won: its reward.
        int since = 0;
        yield return new Scene
        {
            Name = "run_reward", Note = "the reward after chamber 2's fight", Gameplay = false, MaxFrames = 600,
            Setup = a =>
            {
                since = 0;
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
            },
            FilmWhen = (a, frames) =>
            {
                var phase = a.ShotRunPhase;
                if (phase == Shaolin36.Core.Runs.RunPhase.Reward && a.ShotRunChamber >= 2) return ++since > 10;
                if (frames % 5 != 0) return false;
                if (a.ShotRunFighting)
                {
                    if (!a.ShotDuel.IsOver) a.ShotDuel.Two.TakeHit(a.ShotDuel.Two.Hp, 0);
                    else if (phase == Shaolin36.Core.Runs.RunPhase.Fight) a.ShotFinishRunFight();
                }
                else if (phase == Shaolin36.Core.Runs.RunPhase.Reward) a.ShotRunPress(null);
                else if (phase == Shaolin36.Core.Runs.RunPhase.PlaceMove) a.ShotRunPress(Slot.Triangle);
                else if (phase == Shaolin36.Core.Runs.RunPhase.Roam) a.ShotGoThrough(0);
                else if (phase == Shaolin36.Core.Runs.RunPhase.Fight) a.ShotRunPress(Slot.Square);
                return false;
            },
        };
        // Every kind of choice menu (Chan's UI changes, 2026-12-22), and the run won: played on at once until it comes up.
        foreach (var (name, note, want, there) in new (string, string, Shaolin36.Core.Runs.DoorKind[], Func<Arena, bool>)[]
        {
            ("choose_level", "a level-up: its A and B", new[] { Shaolin36.Core.Runs.DoorKind.Strength, Shaolin36.Core.Runs.DoorKind.Mental }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.Upgrade),
            ("choose_gauge", "Medicine: one gauge to raise", new[] { Shaolin36.Core.Runs.DoorKind.Medicine }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.Stats && !a.ShotOfferIsPair),
            ("choose_gauges", "Elixirs: two gauges to raise", new[] { Shaolin36.Core.Runs.DoorKind.Elixirs }, a => a.ShotOfferIsPair),
            ("choose_scroll", "the Secret Scroll", new[] { Shaolin36.Core.Runs.DoorKind.SecretScroll }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.ChooseUpgrade),
            ("choose_which", "the Secret Scroll's level: which technique", new[] { Shaolin36.Core.Runs.DoorKind.SecretScroll }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.PickMove),
            ("choose_new", "a Trial's new techniques", new[] { Shaolin36.Core.Runs.DoorKind.Trial }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.NewMove),
            ("choose_knack", "an Awakening's knacks", new[] { Shaolin36.Core.Runs.DoorKind.Awakening }, a => a.ShotOffer == Shaolin36.Core.Runs.OfferKind.Knack),
            ("run_victory", "the run won", new[] { Shaolin36.Core.Runs.DoorKind.Trial, Shaolin36.Core.Runs.DoorKind.Awakening }, a => a.ShotRunPhase == Shaolin36.Core.Runs.RunPhase.Victory),
        })
        {
            int held = 0;
            yield return new Scene
            {
                Name = name, Note = note, Gameplay = false, Extra = true, MaxFrames = 3000,
                Setup = a =>
                {
                    held = 0;
                    a.ShotRun();
                },
                FilmWhen = (a, _) =>
                {
                    if (there(a)) return ++held > 5;
                    // Won or lost without it: a new run, on another seed.
                    for (int i = 0; i < 8 && !there(a); i++) a.ShotRunOn(want);
                    return false;
                },
            };
        }
        yield return new Scene
        {
            Name = "run_card_long", Note = "the chamber card at its fullest: 第十一房 and the longest tip", Gameplay = false, Extra = true,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotCard(11);
            },
            FilmWhen = (_, frames) => frames >= 10,
        };
        yield return GaugeFlow();
        // Chamber 1 won and its new technique put on △: roaming chamber 1, its doors with their rarity strokes.
        int roamed = 0;
        yield return new Scene
        {
            Name = "run_doors", Note = "roaming chamber 1 after its fight: the doors' rarity strokes", Extra = true, MaxFrames = 600,
            Setup = a =>
            {
                roamed = 0;
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
            },
            FilmWhen = (a, frames) =>
            {
                var phase = a.ShotRunPhase;
                if (phase == Shaolin36.Core.Runs.RunPhase.Roam && a.ShotRunChamber >= 1) return ++roamed > 90;   // (the door you came by has shut)
                if (frames % 5 != 0) return false;
                if (a.ShotRunFighting)
                {
                    if (!a.ShotDuel.IsOver) a.ShotDuel.Two.TakeHit(a.ShotDuel.Two.Hp, 0);
                    else if (phase == Shaolin36.Core.Runs.RunPhase.Fight) a.ShotFinishRunFight();
                }
                else if (phase == Shaolin36.Core.Runs.RunPhase.Reward) a.ShotRunPress(null);
                else if (phase == Shaolin36.Core.Runs.RunPhase.PlaceMove) a.ShotRunPress(Slot.Triangle);
                else if (phase == Shaolin36.Core.Runs.RunPhase.Fight) a.ShotRunPress(Slot.Square);
                return false;
            },
        };
        // Chamber 0 after the first scroll is read and put on □: roaming, with its doors.
        yield return new Scene
        {
            Name = "run_roam", Note = "the run's chamber 0 after the first scroll went on □: roaming, the doors ahead",
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
            },
        };
    }

    /// <summary>
    /// The HUD (phase 6), by name only: the practice fight against the monk held still, with 铁砂掌 on △ (its Qi version needs
    /// 3 full icons) and the gauges set: full, half, low (exhausted, 外功 sealed, the Qi version ready), the dry end just after
    /// a hit, and the pad's glyphs.
    /// </summary>
    private static IEnumerable<Scene> HudScenes()
    {
        foreach (var (name, note, hp, stamina, qi, foeHp, foeStun, sealedYou, statuses, pad) in new (string, string, int, int, int, int, int, bool, bool, bool)[]
        {
            ("hud_full", "full gauges, 4.5 Qi icons (a half-filled bead), the keyboard's glyphs", 0, 0, 45, 0, 0, false, false, false),
            ("hud_half", "half HP and stamina, 2.3 icons (the Qi version wanting), the opponent at 70% HP and half its stun, statuses as words", 50, 50, 23, 30, 0, false, true, false),
            ("hud_low", "low HP, exhausted (the stamina stroke hollow), 外功 sealed (struck through), 3 icons (the Qi version ready)", 88, 999, 30, 70, 0, true, false, false),
            ("hud_pad", "as hud_half with the PlayStation glyphs", 50, 50, 23, 30, 0, false, true, true),
        })
            yield return new Scene
            {
                Name = name, Note = note, Extra = true,
                Setup = a =>
                {
                    a.ShotPractice("monk", (Slot.Triangle, "tiesha_zhang"));
                    a.ShotHudState(hp, stamina, qi, foeHp, foeStun > 0 ? foeStun : name == "hud_half" || name == "hud_pad" ? a.ShotDuel.Two.MaxStunGauge / 2 : 0, sealedYou, statuses);
                    a.ShotGlyphs = pad ? GlyphSet.PlayStation : GlyphSet.Keyboard;
                    a.HoldStill = true;
                },
            };
        // The gauges' three looks side by side (Chan, 2026-12-21: bigger, standing out a bit more): hud_half and hud_low as built
        // (the Gauges specimen) and half way; the scenes above are the full change, the game's default.
        foreach (var (look, suffix) in new[] { (Brand.GaugesSpecimen, "built"), (Brand.GaugesHalfWay, "halfway") })
        foreach (var (name, hp, stamina, qi, foeHp, sealedYou, statuses) in new[]
            { ("hud_half", 50, 50, 23, 30, false, true), ("hud_low", 88, 999, 30, 70, true, false) })
            yield return new Scene
            {
                Name = $"{name}_{suffix}", Note = $"{name} with the gauges {look.Name}", Extra = true,
                Setup = a =>
                {
                    FightHud.Gauges = look;
                    a.ShotPractice("monk", (Slot.Triangle, "tiesha_zhang"));
                    a.ShotHudState(hp, stamina, qi, foeHp, name == "hud_half" ? a.ShotDuel.Two.MaxStunGauge / 2 : 0, sealedYou, statuses);
                    a.ShotGlyphs = GlyphSet.Keyboard;
                    a.HoldStill = true;
                },
            };
        // The dry end of the health stroke a few frames after a hit (it wears away over half a second).
        yield return new Scene
        {
            Name = "hud_damage", Note = "the dry end of the health stroke 4 frames after a 30 HP hit", Extra = true,
            Setup = a =>
            {
                a.ShotPractice("monk", (Slot.Triangle, "tiesha_zhang"));
                a.ShotHudState(10, 20, 15, 0, 0);
                a.ShotGlyphs = GlyphSet.Keyboard;
                a.HoldStill = true;
            },
            FilmWhen = (a, frames) =>
            {
                if (frames == 50) a.ShotDuel.One.TakeHit(30, 0);
                return frames >= 54;
            },
        };
    }

    /// <summary>
    /// Phase 7, the Ink theme, filmed by name: a perfect clash's freeze (ink_clash; on paper since 2026-12-24),
    /// a knockout's first frames (ink_ko), the run's defeat screen (run_defeat), and a second flash refused
    /// inside a second of the first (ink_gap). The pause menu (pause) is one of the standard scenes.
    /// </summary>
    private static IEnumerable<Scene> InkScenes()
    {
        var clash = new ClashScript();
        yield return new Scene
        {
            Name = "ink_clash", Extra = true,
            Note = "your 罗汉拳 1 meets the monk's 铁砂掌 in a perfect clash: the 3rd of its 14 frozen frames, on paper",
            Setup = clash.Setup,
            Script = clash.Input,
            FilmWhen = clash.Filmed,
            MaxFrames = 1500,
        };
        yield return new Scene
        {
            Name = "ink_ko", Note = "you knock the monk out with 罗汉拳 1: the 3rd of the knockout's 26 inverted frames", Extra = true,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotHudState(0, 0, 20, a.ShotDuel.Two.MaxHp - 1, 0);
            },
            Script = WalkInAndPress(Slot.Square),
            FilmWhen = (a, _) => a.ShotDuel.IsOver && a.ShotPage == Brand.Theme.Ink && a.ShotInkAge >= 2,
        };
        yield return new Scene
        {
            Name = "run_defeat", Note = "the demo run's defeat screen over chamber 1's fight, the page inverted", Extra = true, Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
                a.ShotRunPress(Slot.Square);
            },
            FilmWhen = (a, frames) =>
            {
                if (frames == 30) a.ShotDuel.One.TakeHit(a.ShotDuel.One.Hp, 0);
                if (frames == 40 && a.ShotDuel.IsOver) a.ShotFinishRunFight();
                return frames > 45 && a.ShotRunPhase == Shaolin36.Core.Runs.RunPhase.Defeat;
            },
        };
        // Flashes asked for at frames 10, 40, 72 and 100: the 1st and 3rd (62 frames apart) go through, the 2nd and 4th (30 and
        // 28 frames after one) are refused. Filmed at 102, after the 3rd's 20 frames: paper.
        var went = new bool[4];
        yield return new Scene
        {
            Name = "ink_gap", Note = "four knockout flashes asked for at frames 10, 40, 72 and 100: only the 1st and 3rd go through (Q27); filmed at 102, paper",
            Extra = true,
            Setup = a => a.ShotPractice("monk"),
            FilmWhen = (a, frames) =>
            {
                int at = System.Array.IndexOf(new[] { 10, 40, 72, 100 }, frames);
                if (at >= 0) went[at] = a.ShotKoFlash(20);
                if (frames == 101)
                    GD.Print($"fight-shots: ink_gap: flashes went through: {string.Join(", ", went)} " +
                             $"({(went[0] && !went[1] && went[2] && !went[3] ? "as Q27 asks" : "WRONG: expected True, False, True, False")})");
                return frames >= 102;
            },
        };
    }

    /// <summary>
    /// A perfect clash, staged: you walk in; the monk starts 铁砂掌 (its clash window is the 8 frames before its hit, the first
    /// 2 of them perfect); your 罗汉拳 1 is pressed so its hit lands in those 2. If it misses them, the fight starts again
    /// with the next timing. Filmed on the 3rd frozen frame.
    /// </summary>
    private sealed class ClashScript
    {
        private static readonly int[] Offsets = { 0, 1, -1, 2, -2, 3 };
        private int _attempt, _foePress = -1;
        private Shaolin36.Core.Data.Technique? _mine, _theirs;

        public void Setup(Arena a)
        {
            a.ShotPractice("monk", foePut: (Slot.Triangle, "tiesha_zhang"));
            _foePress = -1;
            _mine = a.ShotDuel.One.Loadout[Slot.Square];
            _theirs = a.ShotDuel.Two.Loadout[Slot.Triangle];
        }

        /// <summary>Your press lands your hit on the monk's first perfect frame, give or take this attempt's offset.</summary>
        private int Lead => _theirs!.ClashWindowStart - _mine!.StartupFrames + Offsets[_attempt % Offsets.Length];

        public ShotInput Input(Duel d)
        {
            if (_foePress < 0)
            {
                if (d.DistanceCm > _mine!.ReachCm - 15) return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
                if (!d.One.CanAct || !d.Two.CanAct) return ShotInput.None;
                _foePress = d.Tick + System.Math.Max(0, -Lead);
            }
            var two = d.Tick == _foePress ? SlotInput.Press(Slot.Triangle) : SlotInput.None;
            var one = d.Tick == _foePress + Lead ? SlotInput.Press(Slot.Square) : SlotInput.None;
            return new ShotInput(one, MoveInput.None, two, MoveInput.None);
        }

        public bool Filmed(Arena a, int frames)
        {
            bool perfect = a.ShotDuel.Hits.Any(h => h.Clash == ClashOutcome.PerfectClash);
            if (perfect && a.ShotClock.IsFrozen && a.ShotClock.FrozenFor <= 11) return true;
            if (_foePress >= 0 && a.ShotDuel.Tick > _foePress + _theirs!.TotalFrames && !perfect)
            {
                GD.Print($"fight-shots: no perfect clash with your press {Lead} ticks after the monk's: trying the next timing");
                _attempt++;
                Setup(a);
            }
            return false;
        }
    }

    /// <summary>
    /// By name only, for chasing slowdowns and stalls: the demo run through chamber 0's first door into chamber 1's fight
    /// (run_fight), and a long practice fight that starts again at each KO (perf_long), printing each 5 s what a frame costs and
    /// how many objects are alive.
    /// </summary>
    private static IEnumerable<Scene> ProbeScenes()
    {
        yield return new Scene
        {
            Name = "run_fight", Note = "the demo run: chamber 0's first door, its page, then chamber 1's fight", Extra = true,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
                a.ShotRunPress(Slot.Square);
            },
            FilmWhen = Probe(120, restart: false),
        };
        yield return new Scene
        {
            Name = "run_page", Note = "the demo run: the page after chamber 0's first door, before its fight", Extra = true, Gameplay = false,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
            },
            FilmWhen = (_, frames) => frames >= 20,
        };
        yield return new Scene
        {
            Name = "perf_long", Note = "a long practice fight, started again at each KO, with the cost of a frame printed", Extra = true,
            Setup = a => a.ShotPractice("monk"),
            Script = d =>
            {
                var walk = d.DistanceCm > StrikingDistanceCm ? MoveInput.WalkForward : MoveInput.None;
                var one = d.One.CanAct && d.Tick % 20 == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None;
                var two = d.Two.CanAct && d.Tick % 45 == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None;
                return new ShotInput(one, walk, two, walk);
            },
            FilmWhen = Probe(3600, restart: true),
            MaxFrames = 4000,
        };
        yield return InkCostProbe();
        yield return MarkCostProbe("perf_marks", false);
        yield return MarkCostProbe("perf_marks_ink", true);
        yield return MarkPairProbe("perf_marks_hit", 1);
        yield return MarkPairProbe("perf_marks_heavy", 2);
        yield return MarkPairProbe("perf_trail", 6);
        yield return MarkPairProbe("perf_trails_hit", 7);
        yield return MarkPairProbe("perf_drops", 8);
        yield return MarkPairProbe("perf_clash", 9);
        yield return MarkPairProbe("perf_energy", 10);
        yield return MarkPairProbe("perf_land", 11);
        yield return MarkPairProbe("perf_stun", 12);
        yield return MarkPairProbe("perf_ko", 13);
        yield return MarkPairProbe("perf_perfect", 14);
        yield return MarkPairProbe("perf_dodge", 15);
    }

    /// <summary>Where the two fighters stand for the room's pictures (centimetres): the camera looks at each side of the room in turn.</summary>
    private static readonly (string name, string what, (int x, int z) you, (int x, int z) foe)[] RoomViews =
    {
        ("room_far", "toward the way out (+X)", (-150, 0), (150, 0)),
        ("room_right", "toward the right side (+Z)", (0, -150), (0, 150)),
        ("room_near", "toward the way in (-X)", (150, 0), (-150, 0)),
        ("room_left", "toward the left side (-Z)", (0, 150), (0, -150)),
        ("room_corner", "into a corner, the monk near the walls", (150, 150), (400, 400)),
    };

    /// <summary>
    /// The room from the fight camera (the environment brief, 2026-12-22), by name: the practice arena against the monk looking
    /// each way, chamber 1's fight with its real doors, and the room's GPU cost.
    /// </summary>
    private static IEnumerable<Scene> RoomScenes()
    {
        foreach (var (name, what, you, foe) in RoomViews)
            yield return new Scene
            {
                Name = name, Note = $"the fight camera {what}", Extra = true,
                Setup = a =>
                {
                    a.ShotPractice("monk");
                    a.ShotStand(you, foe);
                },
            };
        // The other rooms from the same cameras: moon_far and so on (hall14: the scripture hall on the big floor, to compare).
        foreach (var (kind, prefix, hall, big) in new[]
                 {
                     (ChamberRoom.RoomKind.MoonGate, "moon", "the moon-gate hall", false),
                     (ChamberRoom.RoomKind.BuddhaHall, "buddha", "the Buddha hall", true),
                     (ChamberRoom.RoomKind.Summit, "summit", "the summit courtyard", true),
                     (ChamberRoom.RoomKind.ScriptureHall, "hall14", "the scripture hall on the big floor", true),
                 })
            foreach (var (name, what, you, foe) in RoomViews)
                yield return new Scene
                {
                    Name = name.Replace("room", prefix), Note = $"{hall}: the fight camera {what}", Extra = true,
                    Setup = a =>
                    {
                        a.ShotPractice("monk");
                        a.ShotBuildRoom(kind, big);
                        a.ShotStand(you, foe);
                    },
                };
        yield return new Scene
        {
            Name = "buddha_close", Note = "the Buddha hall: fighting right in front of the statue", Extra = true,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, true);
                a.ShotStand((60, -330), (0, -620));
            },
        };
        foreach (var percent in new[] { 0, 15, 30, 50 })
            yield return new Scene
            {
                Name = $"buddha_through_{percent}", Note = $"the camera behind the statue, the fight seen through it ({percent}% solid)", Extra = true,
                Setup = a =>
                {
                    ChamberRoom.SeenThrough = percent / 100f;
                    a.ShotPractice("monk");
                    a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, true);
                    a.ShotStand((30, -640), (-40, -380));
                },
            };
        yield return new Scene
        {
            Name = "buddha_through_side", Note = "the fight seen through the statue from its side", Extra = true,
            Setup = a =>
            {
                ChamberRoom.SeenThrough = 0.5f;
                a.ShotPractice("monk");
                a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, true);
                a.ShotStand((400, -690), (560, -600));
                a.ShotLook = (new Vector3(-5f, 3f, -9f), new Vector3(3f, 1.2f, -7.3f));
            },
        };
        double veil = 0;
        foreach (var (probe, through) in new[] { ("perf_buddha_through", 0.5f), ("perf_buddha_gone", 0f) }) yield return new Scene
        {
            Name = probe, Note = "the GPU cost of the fight seen through the statue, and of the same view with it gone", Extra = true,
            Setup = a =>
            {
                veil = 0;
                ChamberRoom.SeenThrough = through;
                a.ShotPractice("monk");
                a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, true);
                a.ShotStand((30, -640), (-40, -380));
            },
            FilmWhen = (a, n) =>
            {
                var rid = a.GetViewport().GetViewportRid();
                if (n == 1) RenderingServer.ViewportSetMeasureRenderTime(rid, true);
                if (n > 60) veil += RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
                if (n < 180) return false;
                GD.Print($"{probe}: GPU ms a frame: {veil / 120:0.00}");
                return true;
            },
        };
        // The camera carried all the way round, past the statue and back: when it gives way, when it is solid again.
        float before = 1;
        int thin = 0, past = 0;
        yield return new Scene
        {
            Name = "buddha_turn", Note = "the camera carried round the fight past the statue", Extra = true, MaxFrames = 1200,
            Setup = a =>
            {
                before = 1;
                thin = past = 0;
                a.ShotPractice("monk");
                a.ShotBuildRoom(ChamberRoom.RoomKind.BuddhaHall, true);
                a.ShotStand((0, -150), (0, -400));
            },
            FilmWhen = (a, n) =>
            {
                float turn = Mathf.Tau * n / 480f;
                a.ShotMove((Mathf.RoundToInt(250 * Mathf.Sin(turn)), -400 + Mathf.RoundToInt(250 * Mathf.Cos(turn))), (0, -400));
                float solid = a.ShotSolid;
                if (solid < 1) thin++;
                if (a.ShotCameraAt.Z < -7.7f) past++;
                if ((solid < 1) != (before < 1)) GD.Print($"buddha_turn: {n / 60f:0.0} s, turned {n * 360 / 480}°, camera {a.ShotCameraAt}: {(solid < 1 ? "gives way" : "solid again")}");
                before = solid;
                if (n < 480) return false;
                GD.Print($"buddha_turn: see-through {thin / 60f:0.0} s of the 8 s turn; the camera was past the plinth's front {past / 60f:0.0} s");
                return true;
            },
        };
        yield return new Scene
        {
            Name = "room_shadow_edge", Note = "a close look at the shadows' edges: a rack's and a post's on the floor", Extra = true,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotStand((-300, -300), (0, -300));
                a.ShotLook = (new Vector3(1.6f, 1.5f, 2.2f), new Vector3(2.4f, 0f, 3.9f));
            },
        };
        yield return new Scene
        {
            Name = "room_doors", Note = "chamber 1's fight at its start: the far wall with its doors locked", Extra = true,
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
                a.ShotGoThrough(0);
                a.ShotRunPress(Slot.Square);
            },
        };
        foreach (var scene in RunRooms()) yield return scene;
        yield return RoomCostProbe("perf_room", ChamberRoom.RoomKind.ScriptureHall);
        yield return RoomCostProbe("perf_moon", ChamberRoom.RoomKind.MoonGate);
        yield return RoomCostProbe("perf_hall14", ChamberRoom.RoomKind.ScriptureHall, true);
        yield return RoomCostProbe("perf_buddha", ChamberRoom.RoomKind.BuddhaHall, true);
        yield return RoomCostProbe("perf_summit", ChamberRoom.RoomKind.Summit, true);
        yield return RoomCostProbe("perf_summit_nosky", ChamberRoom.RoomKind.Summit, true, sky: false);
        yield return new Scene
        {
            Name = "summit_clouds", Note = "the summit courtyard, standing still for 12 seconds (run with --fixed-fps 10 --write-movie to film the clouds)",
            Extra = true, MaxFrames = 1200,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotBuildRoom(ChamberRoom.RoomKind.Summit, true);
                a.ShotStand((-150, 0), (150, 0));
            },
            FilmWhen = (_, n) => n >= 720,
        };
    }

    /// <summary>
    /// Each chamber in its own room (step E6), by name only: a run played on at once to the first rare enemy, mini boss and boss, filmed as
    /// the fight starts, and to the mini boss's hall after it; run_rooms goes from chamber 0 to the boss and checks every chamber's
    /// room, floor and doors, in the fight and after it.
    /// </summary>
    private static IEnumerable<Scene> RunRooms()
    {
        var rare = new[] { Shaolin36.Core.Runs.DoorKind.SecretScroll, Shaolin36.Core.Runs.DoorKind.Elixirs };
        foreach (var (name, note, tier, fighting) in new (string, string, Shaolin36.Core.Runs.EnemyTier?, bool)[]
        {
            ("run_common", "a common door's fight", Shaolin36.Core.Runs.EnemyTier.Common, true),
            ("run_rare", "a rare door's fight: the monk", Shaolin36.Core.Runs.EnemyTier.Rare, true),
            ("run_rare_skillful", "a rare door's fight: the skillful enemy", Shaolin36.Core.Runs.EnemyTier.Rare, true),
            ("run_rare_doors", "a rare door's chamber after the fight", Shaolin36.Core.Runs.EnemyTier.Rare, false),
            ("run_miniboss", "a mini boss's fight", Shaolin36.Core.Runs.EnemyTier.Miniboss, true),
            ("run_miniboss_doors", "a mini boss's chamber after the fight", Shaolin36.Core.Runs.EnemyTier.Miniboss, false),
            ("run_boss", "the boss's fight", Shaolin36.Core.Runs.EnemyTier.Boss, true),
            ("run_rooms", "a whole run, every chamber's room checked", null, true),
        })
        {
            int still = 0, checkedRooms = 0, wrongs = 0;
            string last = "";
            string? who = name == "run_rare" ? "monk" : name == "run_rare_skillful" ? "skillful" : null;
            yield return new Scene
            {
                Name = name, Note = note, Extra = true, MaxFrames = 12000,
                Setup = a => a.ShotRun(),
                FilmWhen = (a, _) =>
                {
                    // (a door swings open for about a second before the next room is built behind the card; only the rooms looked at wait for it)
                    still++;
                    var phase = a.ShotRunPhase;
                    bool roaming = phase == Shaolin36.Core.Runs.RunPhase.Roam, fight = a.ShotRunFighting && !a.ShotDuel.IsOver;
                    bool look = tier == null || a.ShotChamber().Tier == tier;
                    if (fight || roaming)
                    {
                        if (still < (look ? 8 : 2)) return false;
                        var at = a.ShotChamber();
                        if (tier == null)
                        {
                            var line = $"run_rooms: chamber {a.ShotRunChamber} {(fight ? "fight" : "after")}: {at.Tier?.ToString() ?? "nobody"}, {at.Room}, {at.Floor} cm";
                            if (line != last)
                            {
                                checkedRooms++;
                                if (at.Wrong.Length > 0) { wrongs++; GD.PushError($"{line}: {at.Wrong}"); }
                                GD.Print(last = line);
                            }
                            if (at.Tier == Shaolin36.Core.Runs.EnemyTier.Boss)
                            {
                                GD.Print($"run_rooms: {checkedRooms} checked, {wrongs} wrong");
                                return true;
                            }
                        }
                        else if (at.Tier == tier && fight == fighting && (who == null || a.ShotRunBrain == who)) return still > 90;
                    }
                    else if (still < (look && phase == Shaolin36.Core.Runs.RunPhase.Fight && !a.ShotRunFighting ? 75 : 2)) return false;
                    still = 0;
                    a.ShotRunOn(tier == null || tier == Shaolin36.Core.Runs.EnemyTier.Rare ? rare : System.Array.Empty<Shaolin36.Core.Runs.DoorKind>());
                    return false;
                },
            };
        }
    }

    /// <summary>The room's cost (perf_room): the GPU time of a frame, standing still, 120 frames looking each way.</summary>
    private static Scene RoomCostProbe(string name, ChamberRoom.RoomKind kind, bool big = false, bool sky = true)
    {
        const int settle = 30, count = 120;
        var sums = new double[RoomViews.Length];
        return new Scene
        {
            Name = name, Note = "the room's GPU cost, standing still, looking each way", Extra = true, MaxFrames = 1200,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotBuildRoom(kind, big);
                if (!sky) a.ShotSky(false);
            },
            FilmWhen = (a, n) =>
            {
                var rid = a.GetViewport().GetViewportRid();
                if (n == 1) RenderingServer.ViewportSetMeasureRenderTime(rid, true);
                int view = (n - 1) / (settle + count), at = (n - 1) % (settle + count);
                if (view >= RoomViews.Length)
                {
                    GD.Print($"{name}: GPU ms a frame: " + string.Join(", ", RoomViews.Select((v, i) => $"{v.name} {sums[i] / count:0.00}"))
                             + $", average {sums.Sum() / count / sums.Length:0.00}");
                    return true;
                }
                if (at == 0) a.ShotStand(RoomViews[view].you, RoomViews[view].foe);
                if (at >= settle) sums[view] += RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
                return false;
            },
        };
    }

    /// <summary>
    /// The Ink pass's cost: the fight standing still, the viewport's GPU time over 240 frames on paper, then 240 with the page
    /// held in Ink (perf_ink, by name).
    /// </summary>
    private static Scene InkCostProbe()
    {
        double paper = 0, ink = 0;
        return new Scene
        {
            Name = "perf_ink", Note = "the Ink pass's GPU cost, standing still", Extra = true, MaxFrames = 700,
            Setup = a => a.ShotPractice("monk"),
            FilmWhen = (a, n) =>
            {
                var rid = a.GetViewport().GetViewportRid();
                if (n == 1) RenderingServer.ViewportSetMeasureRenderTime(rid, true);
                if (n == 300) a.ShotInkHeld = true;
                double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
                if (n > 60 && n <= 300) paper += gpu;
                if (n > 360 && n <= 600) ink += gpu;
                if (n == 600) GD.Print($"perf_ink: GPU {paper / 240:0.00} ms a frame on paper, {ink / 240:0.00} ms with the Ink pass");
                return n >= 600;
            },
        };
    }

    /// <summary>
    /// What a hit's ink costs (perf_marks; perf_marks_ink with the page held in Ink), standing still at striking distance: nothing, a
    /// medium hit's mark and a heavy hit's, each following each other equally often so that neither drift
    /// nor the turn before favours one.
    /// </summary>
    private static Scene MarkCostProbe(string name, bool inkPage)
    {
        var kinds = new[] { "nothing", "medium hit", "heavy hit" };
        const int marks = 3, span = 14, from = 3, to = 11, warm = 90, rounds = 36;
        // The turns: every round steps through the marks by 1 or 2, so each comes after each of the others.
        var turns = new List<(int kind, int start)>();
        int end = warm;
        for (int r = 0; r < rounds; r++)
            for (int i = 0; i < marks; i++, end += span) turns.Add(((r / 2 + i * (1 + r % 2)) % marks, end));
        var gpu = new List<List<double>>[kinds.Length];
        var slowest = new List<double>[kinds.Length];
        var calls = new List<int>[kinds.Length];
        for (int i = 0; i < kinds.Length; i++) (gpu[i], slowest[i], calls[i]) = (new(), new(), new());
        int turn = -1;
        ulong last = 0;
        return new Scene
        {
            Name = name, Note = "the ink marks' GPU cost, taking turns with nothing", Extra = true, MaxFrames = end + 10,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotStand((-60, 0), (60, 0));
                a.ShotInkHeld = inkPage;
            },
            FilmWhen = (a, n) =>
            {
                var view = a.GetViewport();
                var rid = view.GetViewportRid();
                if (n == 1) RenderingServer.ViewportSetMeasureRenderTime(rid, true);
                ulong now = Time.GetTicksUsec();
                double wall = (now - last) / 1000.0;
                last = now;
                if (turn >= 0)
                {
                    var (kind, start) = turns[turn];
                    int at = n - start;
                    if (at >= from && at <= to) gpu[kind][^1].Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid));
                    if (at is >= 1 and <= 4) slowest[kind][^1] = Math.Max(slowest[kind][^1], wall);
                    if (at == 5) calls[kind].Add(RenderingServer.ViewportGetRenderInfo(rid, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame));
                    // One picture of each, to see that it was there.
                    if (at == 12 && gpu[kind].Count == 1) view.GetTexture().GetImage().SavePng(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{name}_{kind}.png"));
                }
                if (n >= end)
                {
                    static double Mid(IEnumerable<double> v)
                    {
                        var s = v.OrderBy(x => x).ToList();
                        return (s[(s.Count - 1) / 2] + s[s.Count / 2]) / 2;
                    }
                    for (int k = 0; k < kinds.Length; k++)
                    {
                        var none = gpu[0].Select(Mid).ToList();
                        var mine = gpu[k].Select(Mid).ToList();
                        int most = Math.Min(none.Count, mine.Count);
                        var by = Enumerable.Range(0, most).Select(i => mine[i] - none[i]).ToList();   // (within a round)
                        double mean = by.Average(), off = Math.Sqrt(by.Sum(x => (x - mean) * (x - mean)) / (most - 1) / most);
                        GD.Print($"{name}: {kinds[k]}: GPU {Mid(mine):0.00} ms ({mean:+0.00;-0.00} on average, {Mid(by):+0.00;-0.00} in the middle, give or take {off:0.00}); slowest of its first 4 frames {Mid(slowest[k]):0.0} ms (worst {slowest[k].Max():0.0}); {calls[k].Average():0.0} draw calls");
                    }
                    return true;
                }
                if (turn + 1 < turns.Count && n == turns[turn + 1].start)
                {
                    turn++;
                    int kind = turns[turn].kind;
                    gpu[kind].Add(new());
                    slowest[kind].Add(0);
                    a.ShotMarkNow(kind);
                }
                return false;
            },
        };
    }

    /// <summary>One mark against nothing, in short turns of nothing, mark, mark, nothing: fine enough to judge a fifth of a millisecond.</summary>
    private static Scene MarkPairProbe(string name, int mark)
    {
        const int span = 9, from = 3, warm = 90, pairs = 140;
        var sums = new double[pairs * 2];
        return new Scene
        {
            Name = name, Note = "one ink mark's GPU cost against nothing, in short turns", Extra = true, MaxFrames = warm + pairs * 2 * span + 10,
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotStand((-60, 0), (60, 0));
            },
            FilmWhen = (a, n) =>
            {
                var rid = a.GetViewport().GetViewportRid();
                if (n == 1) RenderingServer.ViewportSetMeasureRenderTime(rid, true);
                int i = n - warm;
                if (i < 0) return false;
                int turn = i / span, at = i % span;
                // (the frame at 0 still shows the turn before; so do the GPU's times for a frame or two)
                if (at >= from) sums[turn] += RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid) / (span - from);
                if (at == 0 && turn < sums.Length) a.ShotMarkNow(turn % 4 is 1 or 2 ? mark : 0);
                if (i < sums.Length * span - 1) return false;
                var by = Enumerable.Range(0, pairs).Select(p => (sums[2 * p + 1] - sums[2 * p]) * (p % 2 == 0 ? 1 : -1)).OrderBy(x => x).ToList();
                int cut = pairs / 10;   // (without the odd turn another program disturbed)
                var kept = by.Skip(cut).Take(pairs - 2 * cut).ToList();
                double mean = kept.Average(), off = Math.Sqrt(by.Sum(x => (x - by.Average()) * (x - by.Average())) / (pairs - 1) / pairs);
                // (the turns without the mark: a warm or slowed-down laptop shows here first)
                double bare = Enumerable.Range(0, pairs).Average(p => sums[2 * p + (p % 2 == 0 ? 0 : 1)]);
                GD.Print($"{name}: {mean:+0.00;-0.00} ms of GPU a frame (give or take {off:0.00}; plain average {by.Average():+0.00;-0.00}), {pairs} pairs; {bare:0.00} ms without it");
                return true;
            },
        };
    }

    private static Func<Arena, int, bool> Probe(int frames, bool restart)
    {
        ulong last = Time.GetTicksUsec();
        return (a, n) =>
        {
            if (restart && a.ShotDuel.IsOver) a.ShotPractice("monk");
            if (n % 300 == 0)
            {
                ulong now = Time.GetTicksUsec();
                GD.Print($"probe {n}: {(now - last) / 300000.0:0.00} ms a frame (wall), process {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.00} ms, " +
                         $"physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.00} ms, objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)}, " +
                         $"resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)}, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, " +
                         $"orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}, draw calls {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}, " +
                         $"static {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1e6:0.0} MB, managed {GC.GetTotalMemory(false) / 1e6:0.0} MB, tick {a.ShotDuel.Tick}");
                last = now;
            }
            return n >= frames;
        };
    }

    private static byte Bit(Slot slot) => (byte)(1 << (int)slot);

    /// <summary>The distance between the fighters hasn't changed for <paramref name="frames"/> frames.</summary>
    private static Func<Arena, int, bool> StoodStill(int frames)
    {
        int last = -1, still = 0;
        return (a, _) =>
        {
            int now = a.ShotDuel.DistanceCm;
            still = now == last ? still + 1 : 0;
            last = now;
            return still >= frames;
        };
    }

    /// <summary>The first frame you are lower than the frame before, up in the air: the top of a jump.</summary>
    private static Func<Arena, int, bool> Falling()
    {
        int last = 0;
        return (a, _) =>
        {
            int now = a.ShotDuel.HeightCm(a.ShotDuel.One);
            bool top = last > 100 && now < last;
            last = now;
            return top;
        };
    }

    /// <summary>You walk toward the opponent until within the move's reach on <paramref name="slot"/>, then press it once (or press and <paramref name="hold"/> it).</summary>
    internal static Func<Duel, ShotInput> WalkInAndPress(Slot slot, bool hold = false)
    {
        bool pressed = false;
        return d =>
        {
            if (pressed) return hold ? new ShotInput(new SlotInput(0, Bit(slot)), MoveInput.None, SlotInput.None, MoveInput.None) : ShotInput.None;
            var move = d.One.Loadout[slot];
            if (move != null && d.DistanceCm > move.ReachCm - 15)
                return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
            if (!d.One.CanAct) return ShotInput.None;
            pressed = true;
            return new ShotInput(hold ? new SlotInput(Bit(slot), Bit(slot)) : SlotInput.Press(slot), MoveInput.None, SlotInput.None, MoveInput.None);
        };
    }

    public override async void _Ready()
    {
        System.IO.Directory.CreateDirectory(_checks ? System.IO.Path.Combine(_folder, "_check") : _folder);
        _view = new SubViewport
        {
            Size = _size, OwnWorld3D = true, TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(_view);
        // The window shows what's being filmed, fitted to it.
        var show = new TextureRect
        {
            Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        show.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(show);

        var scenes = Scenes().Concat(HudScenes()).Concat(InkScenes()).Concat(RoomScenes()).Concat(ProbeScenes()).Where(s => _only.Count == 0 ? !s.Extra : _only.Contains(s.Name)).ToList();
        foreach (var name in _only.Where(n => scenes.All(s => s.Name != n))) GD.PushWarning($"fight-shots: no scene '{name}'");
        int filmed = 0;
        foreach (var scene in scenes)
        {
            if (await Play(scene)) filmed++;
        }
        GD.Print($"fight-shots: {filmed} of {scenes.Count} scene(s) filmed at {_size.X}x{_size.Y} into {_folder}");
        GetTree().Quit(filmed == scenes.Count ? 0 : 1);
    }

    /// <summary>Plays one scene in a fresh arena and films it. False if its moment never came.</summary>
    private async Task<bool> Play(Scene scene)
    {
        Engine.TimeScale = 1;
        FightHud.Gauges = Brand.GaugesBig;   // the game's gauges, unless the scene asks for another look
        var arena = _makeArena();
        var script = scene.Script;
        arena.Script = script ?? (_ => ShotInput.None);
        _view.AddChild(arena);
        arena.ReduceFlashing = false;
        arena.DramaticCamera = arena.BossCamera = false;
        scene.Setup(arena);
        // The same glyphs on every machine: the keyboard's unless the scene asks for the pad's.
        arena.ShotGlyphs ??= GlyphSet.Keyboard;

        int frames = 0;
        bool ready = false;
        arena.Ticked = () =>
        {
            frames++;
            if (!ready && scene.FilmWhen(arena, frames)) ready = true;
            if (ready) arena.HoldStill = true;
        };
        while (!ready && frames < scene.MaxFrames) await Frames(1);
        if (!ready)
        {
            GD.PushError($"fight-shots: {scene.Name}: its moment never came in {scene.MaxFrames} frames");
            arena.QueueFree();
            await Frames(1);
            return false;
        }
        // Everything holds still while the frame is filmed: the fight (HoldStill) and screen time (shake, sparks).
        Engine.TimeScale = 0;
        scene.BeforeFilm?.Invoke(arena);
        await Frames(3);
        string theme = arena.ShotTitleUp ? "title" : arena.ShotPage == Brand.Theme.Ink ? "ink" : "paper";
        string main = System.IO.Path.Combine(_folder, scene.Name + ".png");
        string check = System.IO.Path.Combine(_folder, "_check", scene.Name);
        Save(main);
        if (!_checks)
        {
            GD.Print($"fight-shots: {scene.Name}");
            Engine.TimeScale = 1;
            arena.QueueFree();
            await Frames(2);
            return true;
        }

        // The world alone: without the HUD.
        var hud = arena.ShotHud;
        bool hudShown = hud.Visible;
        hud.Visible = false;
        await Frames(2);
        Save(check + ".nohud.png");
        Save(check + ".world.png");
        var people = HidePeople(arena);
        await Frames(2);
        Save(check + ".room.png");
        people();
        hud.Visible = hudShown;

        var restore = Mask(arena);
        arena.ShotNoInkPass = true;   // the mask's flat colours as they are
        await Frames(2);
        Save(check + ".mask.png");
        arena.ShotNoInkPass = false;
        restore();

        var signals = HideGroup(Brand.SignalGroup);
        await Frames(2);
        Save(check + ".nosignal.png");
        signals();

        var note = new Godot.Collections.Dictionary
        {
            ["scene"] = scene.Name, ["note"] = scene.Note, ["gameplay"] = scene.Gameplay, ["theme"] = theme, ["emblem"] = arena.ShotEmblem, ["measure_lines"] = scene.MeasureLines, ["lineup"] = scene.LineUp, ["music"] = arena.ShotMusic,
            ["tick"] = arena.ShotDuel.Tick, ["width"] = _size.X, ["height"] = _size.Y,
        };
        System.IO.File.WriteAllText(check + ".json", Json.Stringify(note, "  "));
        GD.Print($"fight-shots: {scene.Name} (tick {arena.ShotDuel.Tick})");

        Engine.TimeScale = 1;
        arena.QueueFree();
        await Frames(2);
        return true;
    }

    private void Save(string path)
    {
        var err = _view.GetTexture().GetImage().SavePng(path);
        if (err != Error.Ok) GD.PushError($"fight-shots: couldn't write {path}: {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    /// <summary>Leaves only the room: no fighters, shadows, fighters' lines, labels or door pads. Returns how to show them again.</summary>
    private static Action HidePeople(Arena arena)
    {
        var undo = new List<Action>();
        foreach (var node in arena.FindChildren("*", nameof(GeometryInstance3D), true, false))
        {
            var g = (GeometryInstance3D)node;
            if (g is not (Label3D or FootShadow or FigureLines or InkMarks or StrikeTrail) && !g.IsInGroup(Brand.SignalGroup) && !Within(g, arena.ShotPlayer) && !Within(g, arena.ShotOpponent)) continue;
            uint layers = g.Layers;
            g.Layers = 0;   // (the arena sets Visible itself every frame)
            undo.Add(() => g.Layers = layers);
        }
        return () => undo.ForEach(u => u());
    }

    /// <summary>
    /// Paints the world flat by what it is (the player, the opponent, the floor, the rest), with no lines, labels, particles or
    /// HUD on black. Returns how to put it all back.
    /// </summary>
    private static Action Mask(Arena arena)
    {
        var undo = new List<Action>();
        var hud = arena.ShotHud;
        bool hudShown = hud.Visible;
        hud.Visible = false;
        undo.Add(() => hud.Visible = hudShown);
        var env = arena.ShotEnvironment;
        var bg = env.BackgroundColor;
        env.BackgroundColor = NothingMask;
        undo.Add(() => env.BackgroundColor = bg);
        var flat = new Dictionary<Color, StandardMaterial3D>();
        foreach (var node in arena.FindChildren("*", nameof(GeometryInstance3D), true, false))
        {
            var g = (GeometryInstance3D)node;
            var material = g.MaterialOverride;
            bool shown = g.Visible;
            uint layers = g.Layers;
            undo.Add(() =>
            {
                g.MaterialOverride = material;
                g.Visible = shown;
                g.Layers = layers;
            });
            if (g is Label3D || g is CpuParticles3D || g is GpuParticles3D || g is FootShadow || g is FigureLines || g is InkMarks || g is StrikeTrail || g.GetParent() is Afterimage || g.Name == "InkLines")
            {
                g.Visible = false;
                g.Layers = 0;   // (the arena shows the opponent's shadow again every frame)
                continue;
            }
            var colour = Within(g, arena.ShotPlayer) ? PlayerMask : Within(g, arena.ShotOpponent) ? OpponentMask
                : g.Name == "Floor" || g.GetParent()?.Name == "Floor" ? FloorMask : WorldMask;
            if (!flat.TryGetValue(colour, out var m))
                flat[colour] = m = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = colour,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,   // a skirt seen from inside is the fighter's too
                };
            g.MaterialOverride = m;
        }
        return () =>
        {
            for (int i = undo.Count - 1; i >= 0; i--) undo[i]();
        };
    }

    private static bool Within(Node node, Node root)
    {
        for (var n = node; n != null; n = n.GetParent())
            if (n == root) return true;
        return false;
    }

    /// <summary>Hides every node of <paramref name="group"/> under the filmed view. Returns how to show them again.</summary>
    private Action HideGroup(string group)
    {
        var undo = new List<Action>();
        foreach (var node in GetTree().GetNodesInGroup(group))
        {
            if (!Within(node, _view)) continue;
            if (node is Node3D n3 && n3.Visible)
            {
                n3.Visible = false;
                undo.Add(() => n3.Visible = true);
            }
            else if (node is CanvasItem c && c.Visible)
            {
                c.Visible = false;
                undo.Add(() => c.Visible = true);
            }
        }
        return () => undo.ForEach(u => u());
    }
}
