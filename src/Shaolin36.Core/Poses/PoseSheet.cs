using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// The pose sheet: the mannequin's key poses, and which pose the fighter shows on each frame.
    ///
    /// Each move needs a wind-up and a strike, looked up by name: "&lt;technique id&gt;.windup" and
    /// "&lt;technique id&gt;.strike" first, then the category's ("waigong.windup", "waigong.strike", ...). So every
    /// category has a default and any one move can have its own. A move can also have more key poses, each reached a
    /// share of the way through its part of the move: "&lt;id&gt;.windup@30" (30% through the startup), "&lt;id&gt;.strike@100"
    /// (the last active frame), "&lt;id&gt;.recovery@50" (halfway through the recovery). A plain ".windup" is "@50" and a plain
    /// ".strike" is "@0"; see <see cref="MoveTimeline"/> for how they're timed. The other states use the <see cref="BasePoses"/>.
    ///
    /// A 擒拿 grab adds keys for after it catches (<see cref="GrabPart"/>), each a share of the way through its own stretch
    /// (see <see cref="MoveTimeline.Segment"/>), and a key with no "@" snaps in on that stretch's first frame:
    /// "&lt;id&gt;.hold@p" the grabber through the hold (龙爪手: until the first tap); "&lt;id&gt;.hitN" and ".hitN@p" after its
    /// Nth strike (through the next window, or for the last strike over the recovery into the stance); "&lt;id&gt;.throw" and
    /// ".throw@p" after the throw, over the recovery into the stance (小擒拿手's kick); "&lt;id&gt;.held@p" and ".heldN@p" the
    /// fighter it holds, through the same stretches. A knocked-down fighter falls back from the pose it was hit in through
    /// "fall" (if the sheet has it) to "down" over the rules' down_fall_frames; a grab break-out steps back through "step".
    ///
    /// A 化劲 parry (少林柔掌) adds the guard it holds after a block, "&lt;id&gt;.guard" with the hands as posed and
    /// "&lt;id&gt;.guard_swapped" with them swapped (each block swaps them, see <see cref="PoseTracker"/>), and a perfect parry's
    /// follow-through, "&lt;id&gt;.parry" (snapped into on the parry) and ".parry@p", timed over the attacker's stagger.
    ///
    /// Walking in a fight (<see cref="WalkPose"/>) plays leg keys, "walk.&lt;way&gt;@p" for each of the eight <see cref="WalkWays"/>,
    /// p the share (0-99%) of one walk cycle (a step of each foot: one foot lifting at @0 and swinging over 0-50, the other over
    /// 50-100), turned by the distance the duel walks (rules walk_stride, walk_back_stride, walk_right_stride, walk_left_stride). A quick step plays
    /// "step.&lt;forward|back|left|right&gt;@p" (1-99%) through its slide and recovery into the stance (without keys for its way,
    /// the base "step" pose). Walk and step keys pose the legs only: the rest of the body keeps the stance. With no enemy about,
    /// the fighter stands at ease ("rest") and jogs ("jog@p", the whole body, p the share of a jog cycle: a stride of each foot).
    /// Pose only: none of this changes the rules (the hitboxes stay where the technique sheet puts them).
    /// </summary>
    public sealed class PoseSheet
    {
        /// <summary>The eight ways a walk cycle goes, clockwise from forward seen from above (the fighter's right is 90 degrees on).</summary>
        public static readonly string[] WalkWays = { "forward", "forwardright", "right", "backright", "back", "backleft", "left", "forwardleft" };

        /// <summary>The four ways a quick step goes, in <see cref="StepDirection"/> order (Forward, Back, Left, Right).</summary>
        public static readonly string[] StepWays = { "forward", "back", "left", "right" };

        public const string WalkPrefix = "walk.";
        public const string StepPrefix = "step.";

        /// <summary>
        /// "walkstart.&lt;way&gt;@p": where round its cycle a fresh walk that way starts (p%, in that way's own keys), the moment
        /// its planted foot is nearest the stance's, so easing out of the stance into the walk hardly slides it (Chan,
        /// 2026-12-14: the body moves only as the legs do). Its rows are the walk's legs there. None: it starts at 0.
        /// </summary>
        public const string WalkStartPrefix = "walkstart.";

        /// <summary>True for a walk or quick step key's name ("walk.forward@25", "step.left@40"): it poses the legs only.</summary>
        public static bool IsLegsOnlyKey(string name) =>
            name.StartsWith(WalkPrefix, StringComparison.OrdinalIgnoreCase) || name.StartsWith(StepPrefix, StringComparison.OrdinalIgnoreCase)
            || name.StartsWith(WalkStartPrefix, StringComparison.OrdinalIgnoreCase);

        // Walk keys by way (WalkWays order) and quick step keys by way (StepWays order), the legs on the stance, in order of percent.
        private readonly List<MoveKey>[] _walk = new List<MoveKey>[8];
        private readonly int[] _walkStart = new int[8]; // permille, by way (walkstart.<way>@p)
        private readonly List<MoveKey>[] _step = new List<MoveKey>[4];

        /// <summary>Poses every sheet must have, for the states that aren't moves.</summary>
        public static readonly string[] BasePoses = { "stance", "hitstun", "stagger", "grabbed", "down", "step" };

        /// <summary>
        /// Poses a sheet may add for the states: "fall", the body flying back at the top of a knockdown's fall; "rest", standing
        /// at ease; "hitstun.high", "hitstun.mid" and "hitstun.low", reeling from a 上路, 中路 or 下路 hit (Chan: head back, body
        /// back, losing balance; without one, "hitstun"); "down_hit", lying face up and struck (a 下路 hit on the floor); "swept",
        /// the legs taken out from under a swept fighter (Chan), in place of "fall" in a sweep's fall.
        /// </summary>
        public static readonly string[] OptionalBasePoses = { "fall", "swept", "rest", "hitstun.high", "hitstun.mid", "hitstun.low", "down_hit", "stumble", "front.down", "front.down_hit" };

        /// <summary>A hit on a fighter lying down: the frames "down_hit" holds before it eases back into "down".</summary>
        public const int DownHitHoldFrames = 6;

        /// <summary>A hit on a fighter lying down: the frames it then takes to ease back into "down".</summary>
        public const int DownHitEaseFrames = 18;

        /// <summary>A jog key's name starts with this: "jog@p", the jog cycle p% round (the whole body; at ease, no enemy about).</summary>
        public const string JogPrefix = "jog@";

        /// <summary>
        /// A run key's name starts with this: "run@p", the run cycle p% round (the whole body; Chan's run, Dec 2026: a quick step held
        /// on). Like the jog, the left foot lands at 0 and the right at 50.
        /// </summary>
        public const string RunPrefix = "run@";

        /// <summary>
        /// The state timelines (Chan, Dec 2026; look only): "&lt;name&gt;@p" keys, p (0-100) the share of the stretch they play over,
        /// from the pose shown when it began (a key at 0 snaps in on its first frame; see <see cref="MoveTimeline.Segment"/>):
        /// "fall@p" a knockdown's or knockout's flight (down_fall_frames, ending on the impact; without them the "fall" pose at
        /// <see cref="FallKeyPercent"/>); "land@p" the landing after it (down_land_frames: the thud and bounce) into "down";
        /// "die@p" knocked out by a blow it blocked, giving way where it stands (ko_collapse_frames) into "front.down" (or "down");
        /// "rise@p" the natural rise (rise_natural_frames) and "kipup@p" the quick rise on a button (rise_frames), from "down"
        /// into the stance; "roll.back@p" and "roll.forward@p" rolling away from and toward the opponent (roll_frames) into the
        /// stance, the back (or the front) leading, turned for the other ways; "stop@p" braking out of a run (run_stop_frames);
        /// "pushback@p" a hit's push of pushback_min or more, over the hitstun; "wall@p" slammed into a wall, from that frame.
        /// "parried@p" staggered by a perfect parry and "clashed@p" by a perfect clash or anything else, waist up only (<see cref="StaggerLine"/>);
        /// "front.&lt;name&gt;" ("front.fall@p", "front.down", ...) = the same for a fighter knocked down face down (鹤形拳 Lv4 B).
        /// </summary>
        public static readonly string[] Timelines = { "fall", "land", "die", "rise", "kipup", "roll.back", "roll.forward", "stop", "pushback", "wall", "parried", "clashed", "stunbreak",
            "front.fall", "front.land", "front.rise", "front.kipup", "front.roll.back", "front.roll.forward" };

        /// <summary>
        /// The hit reactions (Chan, Dec 2026; look only): "react.&lt;height&gt;.&lt;weight&gt;.&lt;side&gt;@p" (p 0-100 of the hitstun, a key at 0
        /// snapping in on the hit), each height (high 上路, mid 中路, low 下路) and weight (light, medium, heavy) with two:
        /// "middle", a blow straight on, and "side", posed for one from the attacker's right hand or foot (landing on this
        /// fighter's left), mirrored for the left (techniques.csv side). Missing ones fall back to "hitstun.&lt;height&gt;".
        /// </summary>
        public const string ReactPrefix = "react.";

        public static readonly string[] ReactHeights = { "high", "mid", "low" };
        public static readonly string[] ReactWeights = { "light", "medium", "heavy" };
        public static readonly string[] ReactSides = { "side", "middle" };

        /// <summary>
        /// A dizzy key's name starts with this: "dizzy@p", the head shake p% round its cycle (the whole body; Chan's dizzy, after a
        /// 狮吼功 hit). It loops every <see cref="DizzyCycleFrames"/> while the fighter is dizzy.
        /// </summary>
        public const string DizzyPrefix = "dizzy@";

        /// <summary>Dizzy (look only): the frames it first shows the hit's own reel (狮吼功: 中路, the body back) before the head shakes.</summary>
        public const int DizzyReelFrames = 10;

        /// <summary>Dizzy (look only): the frames it then takes to ease from the reel into the head shake.</summary>
        public const int DizzyEaseFrames = 12;

        /// <summary>Dizzy (look only): the frames one round of the "dizzy@p" cycle takes (the head left, right and back).</summary>
        public const int DizzyCycleFrames = 32;

        /// <summary>
        /// A kneel key's name starts with this: "kneel@p", the panting p% round one breath (the whole body; Chan's kneel, after a wall
        /// collision that empties the stamina). It loops every <see cref="KneelCycleFrames"/> while the fighter kneels.
        /// </summary>
        public const string KneelPrefix = "kneel@";

        /// <summary>Kneel (look only): the frames it takes to drop from the pose it was in (the hit's reel) onto one knee.</summary>
        public const int KneelDropFrames = 10;

        /// <summary>Kneel (look only): the frames one breath of the "kneel@p" cycle takes.</summary>
        public const int KneelCycleFrames = 30;

        /// <summary>Kneel (look only): the last frames of the kneel, in which it stands back up into the stance.</summary>
        public const int KneelRiseFrames = 12;

        /// <summary>The parts of a 擒拿 grab after it catches, each with its own keys.</summary>
        public enum GrabPart
        {
            /// <summary>The grabber holding (".hold@p"), and after each strike of a multi-strike grab (".hitN").</summary>
            Hold,

            /// <summary>The grabber after the throw (".throw"), over the recovery.</summary>
            Throw,

            /// <summary>The fighter held (".held@p", ".heldN").</summary>
            Held,
        }

        public const string HoldSuffix = ".hold";
        public const string HitSuffix = ".hit";
        public const string ThrowSuffix = ".throw";
        public const string HeldSuffix = ".held";

        public const string GuardSuffix = ".guard";
        public const string GuardSwappedSuffix = ".guard_swapped";
        public const string ParrySuffix = ".parry";

        public const string WindUpSuffix = ".windup";

        /// <summary>
        /// "&lt;id&gt;.tell.windup@p" (Chan, 扫堂腿): the wind-up an opponent plays instead of the move's own when it is going to charge
        /// it (<see cref="Fighters.Fighter.ShowsCharge"/>), so the charge reads from the first frame. Wind-up keys only.
        /// </summary>
        public const string TellSuffix = ".tell";
        public const string StrikeSuffix = ".strike";
        public const string RecoverySuffix = ".recovery";

        private static readonly IReadOnlyList<MoveKey> NoKeys = new MoveKey[0];

        private readonly Dictionary<string, Pose> _poses;

        // Move keys by owner (technique id or category name) and phase, each list in order of percent.
        private readonly Dictionary<string, List<MoveKey>[]> _keys = new Dictionary<string, List<MoveKey>[]>(StringComparer.OrdinalIgnoreCase);

        // 擒拿 keys by owner, then part and strike number (0 = before any strike), each list in order of percent.
        private readonly Dictionary<string, Dictionary<(GrabPart, int), List<MoveKey>>> _grabKeys =
            new Dictionary<string, Dictionary<(GrabPart, int), List<MoveKey>>>(StringComparer.OrdinalIgnoreCase);

        // 化劲 parry keys by owner: its perfect parry's follow-through, in order of percent.
        private readonly Dictionary<string, List<MoveKey>> _parryKeys = new Dictionary<string, List<MoveKey>>(StringComparer.OrdinalIgnoreCase);

        private enum ParryKey { Guard, GuardSwapped, Parry }

        public PoseSheet(IEnumerable<Pose> poses)
        {
            _poses = new Dictionary<string, Pose>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in poses) _poses[p.Name] = p;
            Stance = Find("stance") ?? new Pose("stance");
            for (int i = 0; i < _walk.Length; i++) _walk[i] = new List<MoveKey>();
            for (int i = 0; i < _step.Length; i++) _step[i] = new List<MoveKey>();
            foreach (var p in _poses.Values)
            {
                if (TryParseJogKey(p.Name, out int jogAt) == KeyName.Ok)
                {
                    _jog.Add(new MoveKey(p, MovePhase.Strike, jogAt));
                    continue;
                }
                if (TryParseCycleKey(p.Name, RunPrefix, out int runAt) == KeyName.Ok)
                {
                    _run.Add(new MoveKey(p, MovePhase.Strike, runAt));
                    continue;
                }
                var timeline = TryParseTimelineKey(p.Name, out var family, out int timelineAt, out _);
                if (timeline == KeyName.Ok)
                {
                    if (!_timelines.TryGetValue(family, out var tl))
                    {
                        tl = new List<MoveKey>();
                        _timelines[family] = tl;
                    }
                    tl.Add(new MoveKey(p, MovePhase.Strike, timelineAt));
                    continue;
                }
                if (timeline == KeyName.BadPercent) continue;
                if (TryParseCycleKey(p.Name, DizzyPrefix, out int dizzyAt) == KeyName.Ok)
                {
                    _dizzy.Add(new MoveKey(p, MovePhase.Strike, dizzyAt));
                    continue;
                }
                if (TryParseCycleKey(p.Name, KneelPrefix, out int kneelAt) == KeyName.Ok)
                {
                    _kneel.Add(new MoveKey(p, MovePhase.Strike, kneelAt));
                    continue;
                }
                if (TryParseWalkStart(p.Name, out int startWay, out int startAt, out _) == KeyName.Ok)
                {
                    _walkStart[startWay] = startAt * 10;
                    continue;
                }
                if (TryParseLegsKey(p.Name, out bool walk, out int way, out int legsAt, out _) == KeyName.Ok)
                {
                    (walk ? _walk : _step)[way].Add(new MoveKey(Stance.WithLegsOf(p), MovePhase.Strike, legsAt));
                    continue;
                }
                if (TryParseParryKey(p.Name, out var parryOwner, out var kind, out int parryAt, out _) == KeyName.Ok)
                {
                    if (kind != ParryKey.Parry) continue; // the guards are looked up by name
                    if (!_parryKeys.TryGetValue(parryOwner, out var follow))
                    {
                        follow = new List<MoveKey>();
                        _parryKeys[parryOwner] = follow;
                    }
                    follow.Add(new MoveKey(p, MovePhase.Strike, parryAt));
                    continue;
                }
                if (TryParseGrabKey(p.Name, out var grabOwner, out var part, out int n, out int at, out _) == KeyName.Ok)
                {
                    if (!_grabKeys.TryGetValue(grabOwner, out var parts))
                    {
                        parts = new Dictionary<(GrabPart, int), List<MoveKey>>();
                        _grabKeys[grabOwner] = parts;
                    }
                    if (!parts.TryGetValue((part, n), out var list))
                    {
                        list = new List<MoveKey>();
                        parts[(part, n)] = list;
                    }
                    list.Add(new MoveKey(p, MovePhase.Strike, at));
                    continue;
                }
                if (TryParseKey(p.Name, out var owner, out var phase, out int percent, out _) != KeyName.Ok) continue;
                if (!_keys.TryGetValue(owner, out var phases))
                {
                    phases = new[] { new List<MoveKey>(), new List<MoveKey>(), new List<MoveKey>() };
                    _keys[owner] = phases;
                }
                phases[(int)phase].Add(new MoveKey(p, phase, percent));
            }
            foreach (var phases in _keys.Values)
                foreach (var list in phases)
                    list.Sort((x, y) => x.Percent != y.Percent ? x.Percent.CompareTo(y.Percent) : string.CompareOrdinal(x.Pose.Name, y.Pose.Name));
            foreach (var parts in _grabKeys.Values)
                foreach (var list in parts.Values)
                    list.Sort((x, y) => x.Percent != y.Percent ? x.Percent.CompareTo(y.Percent) : string.CompareOrdinal(x.Pose.Name, y.Pose.Name));
            foreach (var list in _parryKeys.Values)
                list.Sort((x, y) => x.Percent != y.Percent ? x.Percent.CompareTo(y.Percent) : string.CompareOrdinal(x.Pose.Name, y.Pose.Name));
            foreach (var list in _walk) list.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            foreach (var list in _step) list.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            _jog.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            _run.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            foreach (var list in _timelines.Values) list.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            _dizzy.Sort((x, y) => x.Percent.CompareTo(y.Percent));
            _kneel.Sort((x, y) => x.Percent.CompareTo(y.Percent));
        }

        private readonly List<MoveKey> _jog = new List<MoveKey>();
        private readonly List<MoveKey> _run = new List<MoveKey>();
        private readonly Dictionary<string, List<MoveKey>> _timelines = new Dictionary<string, List<MoveKey>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<MoveKey> _dizzy = new List<MoveKey>();

        /// <summary>
        /// Reads a state timeline's key name, "&lt;name&gt;@p" (one of the <see cref="Timelines"/> or a hit reaction, p 0-100).
        /// </summary>
        private static KeyName TryParseTimelineKey(string name, out string family, out int percent, out string why)
        {
            family = "";
            percent = 0;
            why = "";
            int at = name.LastIndexOf('@');
            if (at <= 0) return KeyName.NotAMoveKey;
            family = name.Substring(0, at).ToLowerInvariant();
            if (family.StartsWith(ReactPrefix, StringComparison.Ordinal))
            {
                var parts = family.Split('.');
                if (parts.Length != 4 || Array.IndexOf(ReactHeights, parts[1]) < 0 || Array.IndexOf(ReactWeights, parts[2]) < 0
                    || Array.IndexOf(ReactSides, parts[3]) < 0)
                {
                    why = "a hit reaction is 'react.<high|mid|low>.<light|medium|heavy>.<side|middle>@<percent>'";
                    return KeyName.BadPercent;
                }
            }
            else if (Array.IndexOf(Timelines, family) < 0) return KeyName.NotAMoveKey;
            if (int.TryParse(name.Substring(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out percent) && percent <= 100)
                return KeyName.Ok;
            why = $"a '{family}' key needs its share of the stretch, @0 to @100, like '{family}@50'";
            return KeyName.BadPercent;
        }

        /// <summary>The keys of state timeline <paramref name="family"/> ("rise", "react.high.light.side", ...), in order; empty if none.</summary>
        public IReadOnlyList<MoveKey> TimelineKeys(string family) =>
            _timelines.TryGetValue(family, out var keys) ? keys : NoKeys;

        /// <summary>True if the sheet has keys for state timeline <paramref name="family"/>.</summary>
        public bool HasTimeline(string family) => _timelines.ContainsKey(family);

        /// <summary>True if the sheet has run keys: then running plays the run cycle (see <see cref="RunPose"/>).</summary>
        public bool HasRun => _run.Count > 0;

        /// <summary>The run <paramref name="permille"/>/1000 of the way round its cycle (the whole body); the jog, or the stance, without run keys.</summary>
        public Pose RunPose(int permille) => Cycle(_run, (permille % 1000 + 1000) % 1000) ?? JogPose(permille);
        private readonly List<MoveKey> _kneel = new List<MoveKey>();

        /// <summary>Reads a jog key's name, "jog@p" (p 0-99, the share of the cycle).</summary>
        private static KeyName TryParseJogKey(string name, out int percent) => TryParseCycleKey(name, JogPrefix, out percent);

        /// <summary>Reads a looping cycle's key name, "&lt;prefix&gt;p" (p 0-99, the share of the cycle).</summary>
        private static KeyName TryParseCycleKey(string name, string prefix, out int percent)
        {
            percent = 0;
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return KeyName.NotAMoveKey;
            return int.TryParse(name.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out percent)
                && percent <= 99 ? KeyName.Ok : KeyName.BadPercent;
        }

        /// <summary>True if the sheet has dizzy keys: then a dizzy fighter shakes its head (see <see cref="Dizzy"/>).</summary>
        public bool HasDizzy => _dizzy.Count > 0;

        /// <summary>
        /// Dizzy <paramref name="since"/> frames after the hit that struck <paramref name="height"/>: the height's reel for
        /// <see cref="DizzyReelFrames"/>, then eased over <see cref="DizzyEaseFrames"/> into the "dizzy@p" head shake, looping every
        /// <see cref="DizzyCycleFrames"/>. Just the reel if the sheet has no dizzy keys.
        /// </summary>
        public Pose Dizzy(HitHeight height, int since)
        {
            var reel = Reeling(height);
            if (!HasDizzy || since < DizzyReelFrames) return reel;
            int t = since - DizzyReelFrames;
            var shake = Cycle(_dizzy, t % DizzyCycleFrames * 1000 / DizzyCycleFrames)!;
            return t >= DizzyEaseFrames ? shake : Pose.Blend(reel, shake, Pose.Ease((t + 1) * 1000 / DizzyEaseFrames));
        }

        /// <summary>The dizzy's slump: the head hanging in the middle of its shake, where <see cref="StunDizzy"/> starts.</summary>
        private Pose Slump => Cycle(_dizzy, SlumpPermille)!;

        private const int SlumpPermille = 250;

        /// <summary>A broken stun gauge's dizzy (look only): the frames it takes to ease into the head shake.</summary>
        public const int StunDizzyEaseFrames = 18;

        /// <summary>
        /// Dizzy from a broken stun gauge, <paramref name="since"/> frames in: from pose <paramref name="from"/> eased over
        /// <see cref="StunDizzyEaseFrames"/> into the "dizzy@p" head shake, starting with the head in the middle. No hit pose of
        /// its own (Chan, 2026-12-24): the hit that broke it, or struck it while dizzy, has already shown its reaction.
        /// </summary>
        public Pose StunDizzy(Pose from, int since)
        {
            var shake = Cycle(_dizzy, (since * 1000 / DizzyCycleFrames + SlumpPermille) % 1000)!;
            return Pose.Blend(from, shake, Pose.Ease((since + 1) * 1000 / StunDizzyEaseFrames));
        }

        /// <summary>True if the sheet has kneel keys: then a kneeling fighter drops onto one knee and pants (see <see cref="Kneel"/>).</summary>
        public bool HasKneel => _kneel.Count > 0;

        /// <summary>
        /// Kneeling <paramref name="since"/> frames, with <paramref name="left"/> frames of it to go (counting this one), having
        /// started from pose <paramref name="from"/> (the hit's reel): eased down onto one knee over <see cref="KneelDropFrames"/>,
        /// panting ("kneel@p", one breath every <see cref="KneelCycleFrames"/>), then eased up into the stance over the last
        /// <see cref="KneelRiseFrames"/>. Just <paramref name="from"/> if the sheet has no kneel keys.
        /// </summary>
        public Pose Kneel(Pose from, int since, int left)
        {
            if (!HasKneel) return from;
            var pose = Cycle(_kneel, since % KneelCycleFrames * 1000 / KneelCycleFrames)!;
            if (since < KneelDropFrames) pose = Pose.Blend(from, pose, Pose.Ease((since + 1) * 1000 / KneelDropFrames));
            if (left <= KneelRiseFrames) pose = Pose.Blend(pose, Stance, Pose.Ease((KneelRiseFrames - left + 1) * 1000 / KneelRiseFrames));
            return pose;
        }

        /// <summary>True if the sheet has jog keys: then moving at ease plays the jog cycle (see <see cref="JogPose"/>).</summary>
        public bool HasJog => _jog.Count > 0;

        /// <summary>The jog <paramref name="permille"/>/1000 of the way round its cycle (the whole body); the stance with no jog keys.</summary>
        public Pose JogPose(int permille) => Cycle(_jog, (permille % 1000 + 1000) % 1000) ?? Stance;

        /// <summary>Standing at ease (no enemy about): the "rest" pose, or null if the sheet has none (then the stance).</summary>
        public Pose? Rest => Find("rest");

        /// <summary>
        /// Reads a walk or quick step key's name: "walk.&lt;way&gt;@p" (one of the <see cref="WalkWays"/>, p 0-99, the share of the
        /// cycle) or "step.&lt;way&gt;@p" (one of the <see cref="StepWays"/>, p 1-99 through the step: the stance is always @100).
        /// </summary>
        private static KeyName TryParseLegsKey(string name, out bool walk, out int way, out int percent, out string why)
        {
            walk = name.StartsWith(WalkPrefix, StringComparison.OrdinalIgnoreCase);
            way = -1;
            percent = 0;
            why = "";
            if (!walk && !name.StartsWith(StepPrefix, StringComparison.OrdinalIgnoreCase)) return KeyName.NotAMoveKey;
            var ways = walk ? WalkWays : StepWays;
            var rest = name.Substring(walk ? WalkPrefix.Length : StepPrefix.Length);
            int sign = rest.IndexOf('@');
            var wayName = (sign >= 0 ? rest.Substring(0, sign) : rest).ToLowerInvariant();
            way = Array.IndexOf(ways, wayName);
            string example = walk ? "'walk.forward@25'" : "'step.left@40'";
            if (way < 0)
            {
                why = $"a {(walk ? "walk" : "quick step")} key goes {string.Join(", ", ways)}, like {example}";
                return KeyName.BadPercent;
            }
            int low = walk ? 0 : 1;
            if (sign < 0 || !int.TryParse(rest.Substring(sign + 1), NumberStyles.None, CultureInfo.InvariantCulture, out percent)
                || percent < low || percent > 99)
            {
                why = walk ? $"a walk key needs its share of the cycle, @0 to @99, like {example}"
                    : $"a quick step key needs its percent, @1 to @99, like {example} (the stance is always @100)";
                return KeyName.BadPercent;
            }
            return KeyName.Ok;
        }

        /// <summary>Reads "walkstart.&lt;way&gt;@p" (<see cref="WalkStartPrefix"/>): one of the <see cref="WalkWays"/>, p 0-99.</summary>
        private static KeyName TryParseWalkStart(string name, out int way, out int percent, out string why)
        {
            way = -1;
            percent = 0;
            why = "";
            if (!name.StartsWith(WalkStartPrefix, StringComparison.OrdinalIgnoreCase)) return KeyName.NotAMoveKey;
            var rest = name.Substring(WalkStartPrefix.Length);
            int sign = rest.IndexOf('@');
            way = Array.IndexOf(WalkWays, (sign >= 0 ? rest.Substring(0, sign) : rest).ToLowerInvariant());
            if (way < 0)
            {
                why = $"a walk start goes {string.Join(", ", WalkWays)}, like 'walkstart.forward@90'";
                return KeyName.BadPercent;
            }
            if (sign < 0 || !int.TryParse(rest.Substring(sign + 1), NumberStyles.None, CultureInfo.InvariantCulture, out percent)
                || percent > 99)
            {
                why = "a walk start needs its share of the cycle, @0 to @99, like 'walkstart.forward@90'";
                return KeyName.BadPercent;
            }
            return KeyName.Ok;
        }

        /// <summary>
        /// Where round the cycle (permille, in the keys of the way nearest <paramref name="degrees"/>) a fresh walk that way
        /// starts: its "walkstart.&lt;way&gt;@p" (<see cref="WalkStartPrefix"/>), or 0.
        /// </summary>
        public int WalkStartPermille(int degrees) => _walkStart[((degrees % 360 + 360) % 360 + 22) / 45 % 8];

        /// <summary>True if the sheet has walk keys: then walking plays the cycle (see <see cref="WalkPose"/>).</summary>
        public bool HasWalk => _walk[0].Count > 0;

        /// <summary>
        /// The walking pose: the walk cycle <paramref name="permille"/>/1000 of the way round, walking <paramref name="degrees"/>
        /// clockwise from forward (90 = to the fighter's right), blending the two nearest of the eight ways. The stance if the
        /// sheet has no walk keys.
        /// </summary>
        public Pose WalkPose(int degrees, int permille)
        {
            if (!HasWalk) return Stance;
            degrees = (degrees % 360 + 360) % 360;
            permille = (permille % 1000 + 1000) % 1000;
            int a = degrees / 45, b = (a + 1) % 8;
            var from = Cycle(_walk[a], permille) ?? Stance;
            var to = Cycle(_walk[b], permille) ?? Stance;
            return Pose.Blend(from, to, degrees % 45 * 1000 / 45);
        }

        /// <summary>
        /// The walking pose, as <see cref="WalkPose(int, int)"/>, of a walk whose first foot was the right
        /// (<paramref name="rightLeads"/>) or the left: a way whose keys start on the other foot is played half a cycle on, so
        /// its feet swing just as this walk's do and neighbouring ways blend foot for foot.
        /// </summary>
        public Pose WalkPose(int degrees, int permille, bool rightLeads)
        {
            if (!HasWalk) return Stance;
            degrees = (degrees % 360 + 360) % 360;
            permille = (permille % 1000 + 1000) % 1000;
            int a = degrees / 45, b = (a + 1) % 8;
            var from = Cycle(_walk[a], WayLeadsRight(a) == rightLeads ? permille : (permille + 500) % 1000) ?? Stance;
            var to = Cycle(_walk[b], WayLeadsRight(b) == rightLeads ? permille : (permille + 500) % 1000) ?? Stance;
            return Pose.Blend(from, to, degrees % 45 * 1000 / 45);
        }

        /// <summary>
        /// True if the walk keys nearest <paramref name="degrees"/> (clockwise from forward) start on the right foot: the one
        /// that lifts more over the first half of the cycle (a knee's step lift). A fresh walk that way starts on it.
        /// </summary>
        public bool WalkLeadsRight(int degrees) => WayLeadsRight(((degrees % 360 + 360) % 360 + 22) / 45 % 8);

        private bool WayLeadsRight(int way)
        {
            int right = 0, left = 0;
            foreach (var k in _walk[way])
                if (k.Percent < 50)
                {
                    right += k.Pose.StepLift(Joint.KneeR);
                    left += k.Pose.StepLift(Joint.KneeL);
                }
            return right > left;
        }

        /// <summary>A looping cycle's pose <paramref name="permille"/>/1000 round, straight between its keys; null with no keys.</summary>
        private static Pose? Cycle(List<MoveKey> keys, int permille)
        {
            if (keys.Count == 0) return null;
            int i = keys.Count - 1;
            while (i >= 0 && keys[i].Percent * 10 > permille) i--;
            var from = i < 0 ? keys[keys.Count - 1] : keys[i];
            int fromAt = i < 0 ? from.Percent * 10 - 1000 : from.Percent * 10;
            var to = i + 1 < keys.Count ? keys[i + 1] : keys[0];
            int toAt = i + 1 < keys.Count ? to.Percent * 10 : to.Percent * 10 + 1000;
            return toAt <= fromAt ? from.Pose : Pose.Blend(from.Pose, to.Pose, (permille - fromAt) * 1000 / (toAt - fromAt));
        }

        /// <summary>The quick step keys (the legs on the stance) for <paramref name="way"/>, in order; empty with none.</summary>
        public IReadOnlyList<MoveKey> StepKeysOf(StepDirection way) =>
            way == StepDirection.None ? NoKeys : _step[(int)way - 1];

        /// <summary>
        /// The frames of a quick step <paramref name="way"/> (over <paramref name="totalFrames"/>, from the stance) on which a foot
        /// lands, in order, the leading foot first: a knee's step lift (<see cref="Pose.StepLift"/>) back to 0 after it was off
        /// the floor. Its footsteps' sound plays on them (Chan, 2026-12-14). Empty with no keys that way.
        /// </summary>
        public IReadOnlyList<int> QuickStepLandings(StepDirection way, int totalFrames)
        {
            var landings = new List<int>();
            var keys = StepKeysOf(way);
            if (keys.Count == 0 || totalFrames <= 0) return landings;
            var timeline = MoveTimeline.Segment(totalFrames, keys, Stance);
            int right = Stance.StepLift(Joint.KneeR), left = Stance.StepLift(Joint.KneeL);
            for (int frame = 0; frame < totalFrames; frame++)
            {
                var p = timeline.At(frame, Stance);
                int r = p.StepLift(Joint.KneeR), l = p.StepLift(Joint.KneeL);
                if (right > 0 && r == 0 || left > 0 && l == 0) landings.Add(frame);
                right = r;
                left = l;
            }
            return landings;
        }

        /// <summary>
        /// A quick step: its way's keys through the slide and the recovery into the stance, from the pose it started in; the
        /// base "step" pose if the sheet has no keys for that way.
        /// </summary>
        private Pose QuickStep(Fighter f, Pose? entry)
        {
            var keys = StepKeysOf(f.QuickStepDirection);
            if (keys.Count == 0 || f.QuickStepRules == null) return Base("step");
            return MoveTimeline.Segment(f.QuickStepRules.TotalFrames, keys, Stance).At(f.QuickStepFrame, entry ?? Stance);
        }

        public int Count => _poses.Count;

        public IEnumerable<string> Names => _poses.Keys;

        public Pose Stance { get; }

        /// <summary>An opponent's own idle stance is a pose called "stance.&lt;name&gt;" (Chan, 2026-12-24: only the hero stands in his 起式).</summary>
        public const string StancePrefix = "stance.";

        private readonly Dictionary<string, PoseSheet> _stances = new Dictionary<string, PoseSheet>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// This sheet for a fighter that stands in "stance.&lt;name&gt;": the same keys, but every move, walk, step and reaction
        /// starts from and eases back into that stance. This sheet itself when there is no such pose. Made once per name.
        /// </summary>
        public PoseSheet WithStance(string name)
        {
            if (_stances.TryGetValue(name, out var sheet)) return sheet;
            var own = Find(StancePrefix + name);
            sheet = own == null ? this : new PoseSheet(_poses.Values.Select(p => p.Name.Equals("stance", StringComparison.OrdinalIgnoreCase) ? own.Named("stance") : p));
            _stances[name] = sheet;
            return sheet;
        }

        public Pose? Find(string name) => _poses.TryGetValue(name, out var p) ? p : null;

        private Pose Base(string name) => Find(name) ?? Stance;

        /// <summary>The category's name in the sheet ("waigong", "fangshen", ...).</summary>
        public static string CategoryName(Category c) => c.ToString().ToLowerInvariant();

        private enum KeyName
        {
            Ok,
            NotAMoveKey,
            BadPercent,
        }

        /// <summary>
        /// Reads a move key's name: "&lt;owner&gt;.windup", ".strike" or ".recovery", optionally "@percent". A plain wind-up is
        /// at 50% and a plain strike at 0%; a recovery key must say its percent.
        /// </summary>
        private static KeyName TryParseKey(string name, out string owner, out MovePhase phase, out int percent, out string why)
        {
            owner = "";
            phase = MovePhase.WindUp;
            percent = 0;
            why = "";
            int dot = name.LastIndexOf('.');
            if (dot <= 0) return KeyName.NotAMoveKey;
            owner = name.Substring(0, dot);
            var suffix = name.Substring(dot);
            string? at = null;
            int sign = suffix.IndexOf('@');
            if (sign >= 0)
            {
                at = suffix.Substring(sign + 1);
                suffix = suffix.Substring(0, sign);
            }

            if (suffix.Equals(WindUpSuffix, StringComparison.OrdinalIgnoreCase))
            {
                phase = MovePhase.WindUp;
                percent = 50;
            }
            else if (suffix.Equals(StrikeSuffix, StringComparison.OrdinalIgnoreCase))
            {
                phase = MovePhase.Strike;
                percent = 0;
            }
            else if (suffix.Equals(RecoverySuffix, StringComparison.OrdinalIgnoreCase))
            {
                phase = MovePhase.Recovery;
            }
            else return KeyName.NotAMoveKey;

            if (at == null)
            {
                if (phase != MovePhase.Recovery) return KeyName.Ok;
                why = $"a recovery key needs its percent, like '{RecoverySuffix}@50' (the stance always comes last)";
                return KeyName.BadPercent;
            }
            if (!int.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out percent))
            {
                why = $"'@{at}' must be a whole percent";
                return KeyName.BadPercent;
            }
            switch (phase)
            {
                case MovePhase.WindUp:
                    if (percent <= 100) return KeyName.Ok;
                    why = $"'@{at}': a wind-up key is @0 to @100";
                    return KeyName.BadPercent;
                case MovePhase.Strike:
                    if (percent >= 1 && percent <= 100) return KeyName.Ok;
                    why = $"'@{at}': a strike key is @1 to @100 (plain '{StrikeSuffix}' is the pose the hit snaps into, @0)";
                    return KeyName.BadPercent;
                default:
                    if (percent >= 1 && percent <= 99) return KeyName.Ok;
                    why = $"'@{at}': a recovery key is @1 to @99 (the stance is always @100)";
                    return KeyName.BadPercent;
            }
        }

        /// <summary>
        /// Reads a 化劲 parry key's name: "&lt;owner&gt;.guard", ".guard_swapped" (no "@"), or ".parry" (the pose it snaps into) and
        /// ".parry@percent" (1-100).
        /// </summary>
        private static KeyName TryParseParryKey(string name, out string owner, out ParryKey kind, out int percent, out string why)
        {
            owner = "";
            kind = ParryKey.Parry;
            percent = 0;
            why = "";
            int dot = name.LastIndexOf('.');
            if (dot <= 0) return KeyName.NotAMoveKey;
            owner = name.Substring(0, dot);
            var suffix = name.Substring(dot);
            string? at = null;
            int sign = suffix.IndexOf('@');
            if (sign >= 0)
            {
                at = suffix.Substring(sign + 1);
                suffix = suffix.Substring(0, sign);
            }
            if (suffix.Equals(GuardSuffix, StringComparison.OrdinalIgnoreCase)) kind = ParryKey.Guard;
            else if (suffix.Equals(GuardSwappedSuffix, StringComparison.OrdinalIgnoreCase)) kind = ParryKey.GuardSwapped;
            else if (suffix.Equals(ParrySuffix, StringComparison.OrdinalIgnoreCase)) kind = ParryKey.Parry;
            else return KeyName.NotAMoveKey;
            if (at == null) return KeyName.Ok;
            if (kind != ParryKey.Parry)
            {
                why = $"'{suffix}' is one pose held after a block: no '@'";
                return KeyName.BadPercent;
            }
            if (!int.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out percent) || percent < 1 || percent > 100)
            {
                why = $"'@{at}': a parry key is @1 to @100, or no '@' for the pose it snaps into on the parry";
                return KeyName.BadPercent;
            }
            return KeyName.Ok;
        }

        /// <summary>
        /// The guard a 化劲 parry (<paramref name="t"/>) holds after a block, its hands as posed or <paramref name="swapped"/>:
        /// "&lt;id&gt;.guard" / ".guard_swapped", else its category's; with none, the end of its window (its last strike key).
        /// </summary>
        public Pose GuardOf(Technique t, bool swapped)
        {
            var suffix = swapped ? GuardSwappedSuffix : GuardSuffix;
            var own = Find(t.Id + suffix) ?? Find(CategoryName(t.Category) + suffix);
            if (own != null) return own;
            if (swapped) return GuardOf(t, false);
            var strikes = KeysOf(t, MovePhase.Strike);
            return strikes.Count > 0 ? strikes[strikes.Count - 1].Pose : Stance;
        }

        /// <summary>A 化劲 parry's perfect-parry follow-through keys, in order: its own if it has any, otherwise its category's.</summary>
        public IReadOnlyList<MoveKey> ParryKeysOf(Technique t)
        {
            if (_parryKeys.TryGetValue(t.Id, out var own) && own.Count > 0) return own;
            if (_parryKeys.TryGetValue(CategoryName(t.Category), out var cat) && cat.Count > 0) return cat;
            return NoKeys;
        }

        /// <summary>
        /// Reads a 擒拿 key's name: "&lt;owner&gt;.hold", ".hitN", ".throw", ".held" or ".heldN" (N = 1 to 10), then "@percent"
        /// (1-100; a ".throw" key 1-99, since the stance comes last) or nothing (the pose it snaps into on the stretch's first frame).
        /// </summary>
        private static KeyName TryParseGrabKey(string name, out string owner, out GrabPart part, out int n, out int percent, out string why)
        {
            owner = "";
            part = GrabPart.Hold;
            n = 0;
            percent = 0;
            why = "";
            int dot = name.LastIndexOf('.');
            if (dot <= 0) return KeyName.NotAMoveKey;
            owner = name.Substring(0, dot);
            var suffix = name.Substring(dot);
            string? at = null;
            int sign = suffix.IndexOf('@');
            if (sign >= 0)
            {
                at = suffix.Substring(sign + 1);
                suffix = suffix.Substring(0, sign);
            }
            int digits = suffix.Length;
            while (digits > 0 && char.IsDigit(suffix[digits - 1])) digits--;
            var word = suffix.Substring(0, digits);
            var number = suffix.Substring(digits);
            bool numbered;
            if (word.Equals(HoldSuffix, StringComparison.OrdinalIgnoreCase)) { part = GrabPart.Hold; numbered = false; }
            else if (word.Equals(HitSuffix, StringComparison.OrdinalIgnoreCase)) { part = GrabPart.Hold; numbered = true; }
            else if (word.Equals(ThrowSuffix, StringComparison.OrdinalIgnoreCase)) { part = GrabPart.Throw; numbered = false; }
            else if (word.Equals(HeldSuffix, StringComparison.OrdinalIgnoreCase)) { part = GrabPart.Held; numbered = number.Length > 0; }
            else return KeyName.NotAMoveKey;

            if (numbered)
            {
                if (number.Length == 0 || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out n) || n < 1 || n > 10)
                {
                    why = $"'{suffix}' needs the strike it follows, 1 to 10 (like '{HitSuffix}1')";
                    return KeyName.BadPercent;
                }
            }
            else if (number.Length > 0)
            {
                why = $"'{suffix}': only '{HitSuffix}N' and '{HeldSuffix}N' take a strike number";
                return KeyName.BadPercent;
            }

            if (at == null) return KeyName.Ok;
            int top = part == GrabPart.Throw ? 99 : 100;
            if (!int.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out percent) || percent < 1 || percent > top)
            {
                why = $"'@{at}': a grab key is @1 to @{top}" + (top == 99 ? " (the stance is always @100)" : "") + ", or no '@' to snap in on the first frame";
                return KeyName.BadPercent;
            }
            return KeyName.Ok;
        }

        /// <summary>
        /// The 擒拿 keys <paramref name="t"/> uses for <paramref name="part"/> after <paramref name="strikes"/> strikes (0 for the
        /// hold, the throw and the fighter held before any strike), in order: its own if it has any, otherwise its category's.
        /// </summary>
        public IReadOnlyList<MoveKey> GrabKeysOf(Technique t, GrabPart part, int strikes)
        {
            if (_grabKeys.TryGetValue(t.Id, out var own) && own.TryGetValue((part, strikes), out var mine) && mine.Count > 0) return mine;
            if (_grabKeys.TryGetValue(CategoryName(t.Category), out var cat) && cat.TryGetValue((part, strikes), out var theirs) && theirs.Count > 0) return theirs;
            return NoKeys;
        }

        /// <summary>
        /// The key poses <paramref name="t"/> uses in <paramref name="phase"/>, in order: its own if it has any for that phase,
        /// otherwise its category's.
        /// </summary>
        public IReadOnlyList<MoveKey> KeysOf(Technique t, MovePhase phase)
        {
            if (_keys.TryGetValue(t.Id, out var own) && own[(int)phase].Count > 0) return own[(int)phase];
            if (_keys.TryGetValue(CategoryName(t.Category), out var cat) && cat[(int)phase].Count > 0) return cat[(int)phase];
            return NoKeys;
        }

        /// <summary>
        /// The frame of move <paramref name="t"/> (0 = the press) on which it reaches the key named <paramref name="key"/>
        /// ("qinggong.strike@25"), or -1 if the move doesn't show that key (it has its own keys for that part, or the key
        /// isn't a wind-up, strike or recovery key). For the hand studio: how the game holds the figure at that moment.
        /// </summary>
        public int FrameOfKey(Technique t, string key)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            foreach (var phase in new[] { MovePhase.WindUp, MovePhase.Strike, MovePhase.Recovery })
            {
                var keys = KeysOf(t, phase);
                for (int i = 0; i < keys.Count; i++)
                    if (keys[i].Pose.Name == key) return MoveTimeline.KeyFrame(t, phase, i, keys[i].Percent);
            }
            return -1;
        }

        /// <summary>The wind-up the move ends its startup in (its last wind-up key), or the stance if it has none.</summary>
        public Pose WindUpOf(Technique t)
        {
            var keys = KeysOf(t, MovePhase.WindUp);
            return keys.Count > 0 ? keys[keys.Count - 1].Pose : Stance;
        }

        /// <summary>The pose the hit snaps into on its first active frame, or the stance if it has none.</summary>
        public Pose StrikeOf(Technique t)
        {
            var keys = KeysOf(t, MovePhase.Strike);
            return keys.Count > 0 ? keys[0].Pose : Stance;
        }

        /// <summary>
        /// The move's key poses timed to its frame data. For a 轻功 dash, <paramref name="way"/> turns its keys the way it leaps
        /// (see <see cref="DashWay"/>): the run-up a share at a time, the flight all the way, and the spin on the floor on round
        /// to facing the opponent. The default shows them as posed; <paramref name="mirrored"/> plays them left for right
        /// (<see cref="Fighter.PosesMirrored"/>: 罗汉拳's side attack circling right).
        /// </summary>
        public MoveTimeline TimelineOf(Technique t, DashWay way = default, bool mirrored = false)
        {
            var windUp = KeysOf(t, MovePhase.WindUp);
            var flight = KeysOf(t, MovePhase.Strike);
            var recovery = KeysOf(t, MovePhase.Recovery);
            if (mirrored)
            {
                windUp = Mirrored(windUp);
                flight = Mirrored(flight);
                recovery = Mirrored(recovery);
            }
            if (way.AsPosed) return MoveTimeline.Of(t, windUp, flight, recovery, Stance);
            var turnedWindUp = new MoveKey[windUp.Count];
            for (int i = 0; i < windUp.Count; i++)
                turnedWindUp[i] = new MoveKey(way.ApplyWindUp(windUp[i].Pose, windUp[i].Percent), windUp[i].Phase, windUp[i].Percent);
            var turnedFlight = new MoveKey[flight.Count];
            for (int i = 0; i < flight.Count; i++) turnedFlight[i] = new MoveKey(way.Apply(flight[i].Pose), flight[i].Phase, flight[i].Percent);
            // where the flight lands as posed (mirrored if the way is), for the spin on the floor
            var lastFlight = flight.Count > 0 ? flight[flight.Count - 1].Pose : windUp.Count > 0 ? windUp[windUp.Count - 1].Pose : Stance;
            int landed = (way.Mirrors ? lastFlight.Mirrored() : lastFlight).Yaw(Joint.Body);
            var poses = new List<Pose>(recovery.Count);
            foreach (var k in recovery) poses.Add(k.Pose);
            var spun = way.ApplyRecovery(poses, landed);
            var turnedRecovery = new MoveKey[recovery.Count];
            for (int i = 0; i < recovery.Count; i++) turnedRecovery[i] = new MoveKey(spun[i], recovery[i].Phase, recovery[i].Percent);
            return MoveTimeline.Of(t, turnedWindUp, turnedFlight, turnedRecovery, Stance);
        }

        /// <summary>Problems with the hands against the hand sheet: a hand row naming a form hands.csv doesn't have.</summary>
        public List<string> CheckHands(HandSheet hands)
        {
            var errors = new List<string>();
            foreach (var pose in _poses.Values)
                foreach (var h in new[] { Joint.HandR, Joint.HandL })
                    foreach (var share in pose.Hand(h).Shares)
                        if (hands.Find(share.Form) == null)
                            errors.Add($"pose '{pose.Name}' {Joints.Name(h)}: no hand form '{share.Form}' in hands.csv");
            return errors;
        }

        /// <summary>
        /// Problems with the sheet against the techniques: a base pose missing, a move with no wind-up or strike pose,
        /// a move pose named after a technique or category that doesn't exist (a typo would be silently ignored), a bad
        /// key name or percent, or two keys at the same point.
        /// </summary>
        public List<string> Check(IEnumerable<Technique> techniques)
        {
            var errors = new List<string>();
            foreach (var name in BasePoses)
                if (Find(name) == null) errors.Add($"missing pose '{name}'");

            var owners = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Category c in Enum.GetValues(typeof(Category))) owners.Add(CategoryName(c));
            foreach (var t in techniques)
            {
                owners.Add(t.Id);
                if (t.HasCharge) owners.Add(t.Id + TellSuffix);
                if (KeysOf(t, MovePhase.WindUp).Count == 0)
                    errors.Add($"'{t.Id}' has no wind-up pose: add '{t.Id}{WindUpSuffix}' or '{CategoryName(t.Category)}{WindUpSuffix}'");
                if (KeysOf(t, MovePhase.Strike).Count == 0)
                    errors.Add($"'{t.Id}' has no strike pose: add '{t.Id}{StrikeSuffix}' or '{CategoryName(t.Category)}{StrikeSuffix}'");
            }

            var grabs = new Dictionary<string, Technique>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in techniques) if (t.IsGrab) grabs[t.Id] = t;
            var parries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in techniques) if (t.PerfectParryFrames > 0) parries.Add(t.Id);
            foreach (var name in _poses.Keys)
            {
                // The state poses with a dot in their name ("hitstun.high") aren't move keys.
                if (Array.IndexOf(OptionalBasePoses, name.ToLowerInvariant()) >= 0) continue;
                if (name.StartsWith(StancePrefix, StringComparison.OrdinalIgnoreCase) && name.Length > StancePrefix.Length) continue;
                var jogKey = TryParseJogKey(name, out _);
                if (jogKey == KeyName.BadPercent) errors.Add($"pose '{name}': a jog key needs its share of the cycle, @0 to @99, like 'jog@25'");
                if (jogKey != KeyName.NotAMoveKey) continue;
                var runKey = TryParseCycleKey(name, RunPrefix, out _);
                if (runKey == KeyName.BadPercent) errors.Add($"pose '{name}': a run key needs its share of the cycle, @0 to @99, like 'run@25'");
                if (runKey != KeyName.NotAMoveKey) continue;
                var timelineKey = TryParseTimelineKey(name, out _, out _, out var timelineWhy);
                if (timelineKey == KeyName.BadPercent) errors.Add($"pose '{name}': {timelineWhy}");
                if (timelineKey != KeyName.NotAMoveKey) continue;
                var dizzyKey = TryParseCycleKey(name, DizzyPrefix, out _);
                if (dizzyKey == KeyName.BadPercent) errors.Add($"pose '{name}': a dizzy key needs its share of the head shake, @0 to @99, like 'dizzy@25'");
                if (dizzyKey != KeyName.NotAMoveKey) continue;
                var kneelKey = TryParseCycleKey(name, KneelPrefix, out _);
                if (kneelKey == KeyName.BadPercent) errors.Add($"pose '{name}': a kneel key needs its share of the breath, @0 to @99, like 'kneel@50'");
                if (kneelKey != KeyName.NotAMoveKey) continue;
                var startKey = TryParseWalkStart(name, out _, out _, out var startWhy);
                if (startKey == KeyName.BadPercent) errors.Add($"pose '{name}': {startWhy}");
                if (startKey != KeyName.NotAMoveKey) continue;
                var legsKey = TryParseLegsKey(name, out _, out _, out _, out var legsWhy);
                if (legsKey == KeyName.BadPercent) errors.Add($"pose '{name}': {legsWhy}");
                if (legsKey != KeyName.NotAMoveKey) continue;
                var parryKey = TryParseParryKey(name, out var parryOwner, out _, out _, out var parryWhy);
                if (parryKey == KeyName.BadPercent)
                {
                    errors.Add($"pose '{name}': {parryWhy}");
                    continue;
                }
                if (parryKey == KeyName.Ok)
                {
                    if (!parryOwner.Equals(CategoryName(Category.Fangshen), StringComparison.OrdinalIgnoreCase) && !parries.Contains(parryOwner))
                        errors.Add($"pose '{name}': guard and parry keys belong to a 化劲 parry ('{CategoryName(Category.Fangshen)}' or a technique with 'perfect_parry'), not '{parryOwner}'");
                    continue;
                }
                var grabKey = TryParseGrabKey(name, out var grabOwner, out var part, out int n, out _, out var grabWhy);
                if (grabKey == KeyName.BadPercent)
                {
                    errors.Add($"pose '{name}': {grabWhy}");
                    continue;
                }
                if (grabKey == KeyName.Ok)
                {
                    bool category = grabOwner.Equals(CategoryName(Category.Qinna), StringComparison.OrdinalIgnoreCase);
                    if (!category && !grabs.ContainsKey(grabOwner))
                        errors.Add($"pose '{name}': grab keys belong to a 擒拿 grab ('{CategoryName(Category.Qinna)}' or a technique with 'hold'), not '{grabOwner}'");
                    else if (!category && n > 0 && n > grabs[grabOwner].GrabHits)
                        errors.Add($"pose '{name}': '{grabOwner}' strikes {grabs[grabOwner].GrabHits} time(s) while it holds, so there's no strike {n}");
                    else if (!category && part == GrabPart.Throw && grabs[grabOwner].IsMultiGrab)
                        errors.Add($"pose '{name}': '{grabOwner}' strikes instead of throwing: use '{grabOwner}{HitSuffix}{grabs[grabOwner].GrabHits}' for its last strike");
                    else if (!category && part == GrabPart.Held && n > 0 && n >= grabs[grabOwner].GrabHits)
                        errors.Add($"pose '{name}': after the last strike the fighter isn't held any more (they're knocked down or let go)");
                    continue;
                }
                var parsed = TryParseKey(name, out var owner, out _, out _, out var why);
                if (parsed == KeyName.NotAMoveKey)
                {
                    if (name.IndexOf('.') >= 0)
                        errors.Add($"pose '{name}' must end in {WindUpSuffix}, {StrikeSuffix} or {RecoverySuffix}@<percent> (wind-up and strike keys may add @<percent> too)");
                    else if (Array.IndexOf(BasePoses, name.ToLowerInvariant()) < 0 && Array.IndexOf(OptionalBasePoses, name.ToLowerInvariant()) < 0)
                        errors.Add($"pose '{name}' is not used: name it after a state ({string.Join(", ", BasePoses)}) or '<technique or category>{WindUpSuffix}' / '{StrikeSuffix}'");
                }
                else if (parsed == KeyName.BadPercent) errors.Add($"pose '{name}': {why}");
                else if (!owners.Contains(owner)) errors.Add($"pose '{name}': no technique or category called '{owner}'");
                else if (owner.EndsWith(TellSuffix, StringComparison.OrdinalIgnoreCase) && !name.Substring(owner.Length).StartsWith(WindUpSuffix, StringComparison.OrdinalIgnoreCase))
                    errors.Add($"pose '{name}': a charge's tell has wind-up keys only ('{owner}{WindUpSuffix}@<percent>'); its strike is the move's own");
            }

            foreach (var pair in _keys)
            {
                foreach (var list in pair.Value)
                    for (int i = 1; i < list.Count; i++)
                        if (list[i].Percent == list[i - 1].Percent)
                            errors.Add($"poses '{list[i - 1].Pose.Name}' and '{list[i].Pose.Name}' are both {list[i].Percent}% through the same part of the move");
                var strikes = pair.Value[(int)MovePhase.Strike];
                if (strikes.Count > 0 && strikes[0].Percent != 0)
                    errors.Add($"'{pair.Key}' has strike keys but no '{pair.Key}{StrikeSuffix}': the pose the hit snaps into on its first active frame");
            }
            foreach (var parts in _grabKeys.Values)
                foreach (var list in parts.Values)
                    for (int i = 1; i < list.Count; i++)
                        if (list[i].Percent == list[i - 1].Percent)
                            errors.Add($"poses '{list[i - 1].Pose.Name}' and '{list[i].Pose.Name}' are both {list[i].Percent}% through the same part of the grab");
            foreach (var list in _parryKeys.Values)
                for (int i = 1; i < list.Count; i++)
                    if (list[i].Percent == list[i - 1].Percent)
                        errors.Add($"poses '{list[i - 1].Pose.Name}' and '{list[i].Pose.Name}' are both {list[i].Percent}% through the parry");
            if (HasWalk || Array.Exists(_walk, l => l.Count > 0))
                for (int w = 0; w < _walk.Length; w++)
                    if (_walk[w].Count < 2)
                        errors.Add($"the walk cycle needs at least 2 keys each way: 'walk.{WalkWays[w]}@p' has {_walk[w].Count}");
            if (_jog.Count == 1) errors.Add($"the jog cycle needs at least 2 keys: 'jog@p' has 1");
            if (_run.Count == 1) errors.Add($"the run cycle needs at least 2 keys: 'run@p' has 1");
            foreach (var pair in _timelines)
                for (int i = 1; i < pair.Value.Count; i++)
                    if (pair.Value[i].Percent == pair.Value[i - 1].Percent)
                        errors.Add($"poses '{pair.Value[i - 1].Pose.Name}' and '{pair.Value[i].Pose.Name}' are both {pair.Value[i].Percent}% through '{pair.Key}'");
            if (_dizzy.Count == 1) errors.Add($"the dizzy head shake needs at least 2 keys: 'dizzy@p' has 1");
            if (_kneel.Count == 1) errors.Add($"the kneel's breath needs at least 2 keys: 'kneel@p' has 1");
            return errors;
        }

        /// <summary>
        /// The pose a fighter shows this frame. <paramref name="entry"/> is what it showed when its current move started
        /// (so a string's next hit winds up from the last hit, not from the stance); leave it null to start from the stance.
        /// <paramref name="joinedAt"/>: the move's first frame shown, when it was joined part-way (a charge let go drops back into
        /// its kick's wind-up, <see cref="MoveTimeline.At(int, Pose, int)"/>); 0 otherwise. <paramref name="hitTail"/>: how many
        /// frames after its hitstun a hit reaction reaches the stance (the <see cref="PoseTracker"/> shows those).
        /// </summary>
        /// <summary>
        /// The move frame whose pose to show. A landed hit with hit_recovery (打穴冲指) ends the move early
        /// (<see cref="Fighter.MoveEndFrame"/>): then the recovery's keys and its settle into the stance play over the frames
        /// actually left, so it reaches the stance on its last frame instead of jumping into it. Otherwise the frame itself.
        /// </summary>
        private static int ShownFrame(Fighter f, Technique t)
        {
            int start = t.StartupFrames + t.ActiveFrames, full = t.RecoveryFrames;
            int left = f.MoveEndFrame - start;
            if (f.State != FighterState.Recovery || t.HitRecoveryFrames <= 0 || left <= 0 || left >= full || f.MoveFrame < start) return f.MoveFrame;
            int r = f.MoveFrame - start;
            return start + Math.Min(full - 1, ((r + 1) * full + left / 2) / left - 1);
        }

        public Pose PoseAt(Fighter f, Pose? entry = null, int joinedAt = 0, int hitTail = 0)
        {
            if (f.IsDown) return KnockedOut(f, entry);
            switch (f.State)
            {
                case FighterState.Startup:
                case FighterState.Active:
                case FighterState.Recovery:
                {
                    var t = f.Technique!;
                    if (f.IsHolding) return HoldAt(t, f.GrabHitsDone, f.HoldFrame, MovePose(t, f.MoveFrame, entry));
                    if (f.AfterHold != HoldEnd.None && f.State == FighterState.Recovery)
                    {
                        var after = AfterHold(f, entry);
                        if (after != null) return after;
                    }
                    // Chan: an opponent going to charge (扫堂腿) shows its charge from the first frame of the wind-up.
                    if (f.ShowsCharge && _keys.TryGetValue(t.Id + TellSuffix, out var tell) && tell[(int)MovePhase.WindUp].Count > 0)
                        return MoveTimeline.Of(t, tell[(int)MovePhase.WindUp], KeysOf(t, MovePhase.Strike), KeysOf(t, MovePhase.Recovery), Stance)
                            .At(f.MoveFrame, entry ?? Stance);
                    return joinedAt > 0
                        ? TimelineOf(t, DashWay.Of(f), f.PosesMirrored).At(f.MoveFrame, entry ?? Stance, joinedAt)
                        : MovePose(t, ShownFrame(f, t), entry, DashWay.Of(f), f.PosesMirrored);
                }
                case FighterState.Hitstun:
                    // The hit that broke their poise (Chan's stumble) has its own pose, if the sheet has one.
                    return Reaction(f, entry, hitTail);
                case FighterState.Recoil:
                    return f.SteppingBack ? StepBack(f, entry) : Base("hitstun");
                case FighterState.Stagger:
                {
                    var line = StaggerLine(f, entry, hitTail, out var staggerFrom, out int staggerFrame);
                    return line == null ? Base("stagger") : line.At(staggerFrame, staggerFrom);
                }
                case FighterState.Dizzy:
                {
                    int since = f.StunTotalFrames - f.StunFramesLeft;
                    // A broken stun gauge: straight into the head shake from whatever it showed (its hit's reaction is already over).
                    return f.IsStunDizzy && HasDizzy ? StunDizzy(entry ?? Stance, since) : Dizzy(f.LastHitHeight, since);
                }
                case FighterState.Kneel: return Kneel(entry ?? Reeling(f.LastHitHeight), f.StunTotalFrames - f.StunFramesLeft, f.StunFramesLeft);
                case FighterState.Grabbed: return Held(f, entry);
                case FighterState.KnockedDown: return Fall(f, entry);
                case FighterState.Rolling: return Roll(f, entry);
                case FighterState.Rising: return Rise(f, entry);
                case FighterState.QuickStep: return QuickStep(f, entry);
                default: return Stance;
            }
        }

        /// <summary>Lying on the floor face up ("down"): knocked down, or KO.</summary>
        private Pose Lying => Base("down");

        /// <summary>A sheet name for a fighter lying face down ("front.&lt;name&gt;"), if <paramref name="front"/> and the sheet has it.</summary>
        private string Facing(bool front, string name) =>
            front && (Find("front." + name) != null || HasTimeline("front." + name)) ? "front." + name : name;

        /// <summary>Knocked down: lying face up ("down"), or face down ("front.down").</summary>
        private Pose LyingAs(bool front) => Find(Facing(front, "down")) ?? Lying;

        /// <summary>Reeling from a hit that struck <paramref name="height"/>: its own "hitstun.&lt;height&gt;", else "hitstun".</summary>
        public Pose Reeling(HitHeight height)
        {
            string name = height == HitHeight.High ? "hitstun.high" : height == HitHeight.Low ? "hitstun.low" : "hitstun.mid";
            return Find(name) ?? Base("hitstun");
        }

        /// <summary>
        /// Lying down after a hit on the floor <paramref name="since"/> frames ago: "down_hit" at once, held
        /// <see cref="DownHitHoldFrames"/>, then eased back into "down" over <see cref="DownHitEaseFrames"/>. "down" without one.
        /// </summary>
        public Pose LyingHit(int since, bool front = false)
        {
            var hit = Find(Facing(front, "down_hit"));
            var lying = LyingAs(front);
            if (hit == null || since < 0 || since >= DownHitHoldFrames + DownHitEaseFrames) return lying;
            if (since < DownHitHoldFrames) return hit;
            return Pose.Blend(hit, lying, Pose.Ease((since - DownHitHoldFrames + 1) * 1000 / DownHitEaseFrames));
        }

        /// <summary>
        /// The grabber holding: <paramref name="strikes"/> strikes done, <paramref name="frame"/> frames into the hold (or since the
        /// latest strike), having caught in pose <paramref name="caught"/>. With no keys for a stretch it stays as the one
        /// before left it (no keys at all: frozen where it caught).
        /// </summary>
        private Pose HoldAt(Technique t, int strikes, int frame, Pose caught)
        {
            var keys = GrabKeysOf(t, GrabPart.Hold, strikes);
            var start = strikes == 0 ? caught : HoldAt(t, strikes - 1, t.HoldFrames - 1, caught);
            return keys.Count == 0 ? start : MoveTimeline.Segment(t.HoldFrames, keys).At(frame, start);
        }

        /// <summary>The grabber after its hold ended: the throw, its last strike or letting go, over its recovery. Null: no keys for it.</summary>
        private Pose? AfterHold(Fighter f, Pose? entry)
        {
            var t = f.Technique!;
            int frame = f.MoveFrame - t.StartupFrames - t.ActiveFrames, r = t.RecoveryFrames;
            if (frame < 0 || r < 1) return null;
            var caught = MovePose(t, t.StartupFrames, entry);
            switch (f.AfterHold)
            {
                case HoldEnd.LetGo:
                {
                    // Nothing to strike: it lets go and settles back from wherever the hold left it (no hold keys: the move's recovery).
                    if (f.GrabHitsDone == 0 && GrabKeysOf(t, GrabPart.Hold, 0).Count == 0) return null;
                    var from = HoldAt(t, f.GrabHitsDone, t.HoldFrames - 1, caught);
                    return Pose.Blend(from, Stance, Pose.Ease((frame + 1) * 1000 / r));
                }
                case HoldEnd.Thrown:
                {
                    var keys = GrabKeysOf(t, GrabPart.Throw, 0);
                    return keys.Count == 0 ? null : MoveTimeline.Segment(r, keys, Stance).At(frame, HoldAt(t, 0, t.HoldFrames - 1, caught));
                }
                case HoldEnd.LastStrike:
                {
                    var keys = GrabKeysOf(t, GrabPart.Hold, t.GrabHits);
                    return keys.Count == 0 ? null : MoveTimeline.Segment(r, keys, Stance).At(frame, HoldAt(t, t.GrabHits - 1, t.HoldFrames - 1, caught));
                }
                default: return null;
            }
        }

        /// <summary>A grabbed fighter: the holder's ".held" keys, from the pose it was caught in; "grabbed" if there are none.</summary>
        private Pose Held(Fighter f, Pose? entry)
        {
            var by = f.GrabbedBy;
            if (by == null || !by.IsHolding) return Base("grabbed");
            return HeldAt(by.Technique!, by.GrabHitsDone, by.HoldFrame, entry ?? Stance);
        }

        private Pose HeldAt(Technique t, int strikes, int frame, Pose caught)
        {
            var keys = GrabKeysOf(t, GrabPart.Held, strikes);
            if (strikes == 0) return keys.Count == 0 ? Base("grabbed") : MoveTimeline.Segment(t.HoldFrames, keys).At(frame, caught);
            var start = HeldAt(t, strikes - 1, t.HoldFrames - 1, caught);
            return keys.Count == 0 ? start : MoveTimeline.Segment(t.HoldFrames, keys).At(frame, start);
        }

        /// <summary>How far into the fall (percent) the body reaches "fall": early, so it's knocked back off its feet at once.</summary>
        public const int FallKeyPercent = 30;

        /// <summary>
        /// Knocked down: over the rules' down_fall_frames the body falls back from the pose it was hit in, through the "fall@p"
        /// keys (Chan, Dec 2026; else the one "fall" pose at <see cref="FallKeyPercent"/>), to lie face up ("down"); then, over
        /// down_land_frames, it lands through the "land@p" keys (the thud) and lies there.
        /// </summary>
        private Pose Fall(Fighter f, Pose? entry)
        {
            var rules = f.DownRules;
            if (rules == null) return Lying;
            if (!rules.IsFalling(f))
            {
                if (f.DownHitAt >= 0) return LyingHit(f.DownFrame - f.DownHitAt, f.FaceDown);
                return Landing(rules, f.DownFrame - rules.FallFrames, f.FaceDown);
            }
            return Falling(rules, f.DownFrame, entry, f.Swept, f.FaceDown);
        }

        /// <summary><paramref name="frame"/> frames into a fall from <paramref name="entry"/>, through "swept" for a sweep.</summary>
        private Pose Falling(DownRules rules, int frame, Pose? entry, bool swept, bool front = false)
        {
            string fall = Facing(front, "fall");
            // Chan's sweep: the legs taken from under them, through "swept" instead (if the sheet has it).
            var sweptPose = swept ? Find("swept") : null;
            IReadOnlyList<MoveKey> keys;
            if (sweptPose == null && HasTimeline(fall)) keys = TimelineKeys(fall);
            else
            {
                var air = sweptPose ?? Find("fall");
                keys = air == null ? NoKeys : new[] { new MoveKey(air, MovePhase.Strike, FallKeyPercent) };
            }
            return MoveTimeline.Segment(rules.FallFrames, keys, LyingAs(front)).At(frame, entry ?? Stance);
        }

        /// <summary><paramref name="frame"/> frames after the fall: the "land@p" keys from "down" (the thud and bounce), then "down".</summary>
        private Pose Landing(DownRules rules, int frame, bool front = false)
        {
            var lying = LyingAs(front);
            string land = Facing(front, "land");
            if (frame < 0 || frame >= rules.LandFrames || !HasTimeline(land)) return lying;
            return MoveTimeline.Segment(rules.LandFrames, TimelineKeys(land), lying).At(frame, lying);
        }

        /// <summary>
        /// Knocked out (Chan, Dec 2026): the body falls and lands as a knockdown's does (<see cref="Fighter.KoFrame"/> frames
        /// since the hit), from the pose it was hit in, and lies there. "down" at once with no down rules.
        /// </summary>
        private Pose KnockedOut(Fighter f, Pose? entry)
        {
            var rules = f.DownRules;
            if (rules == null || f.KoFrame < 0) return Lying;
            if (f.Collapses && HasTimeline("die"))
            {
                // Chan (2026-12-24): a blow it blocked took its last HP, so it staggers, sinks to its knees and drops face down.
                if (f.KoFrame < rules.CollapseFrames)
                    return MoveTimeline.Segment(rules.CollapseFrames, TimelineKeys("die"), LyingAs(true)).At(f.KoFrame, entry ?? Stance);
                return Landing(rules, f.KoFrame - rules.CollapseFrames, true);
            }
            if (f.KoFrame < rules.FallFrames) return Falling(rules, f.KoFrame, entry, false);
            return Landing(rules, f.KoFrame - rules.FallFrames);
        }

        /// <summary>
        /// Getting up: the natural rise ("rise@p" over rise_natural_frames, no button pressed) or the quick one on a button
        /// ("kipup@p" over rise_frames, Chan's 鲤鱼打挺), from the pose it lay in into the stance; eased straight from "down" into
        /// the stance without keys.
        /// </summary>
        private Pose Rise(Fighter f, Pose? entry)
        {
            int total = Math.Max(1, f.GetUpTotalFrames);
            var keys = TimelineKeys(Facing(f.FaceDown, f.RisesNaturally ? "rise" : "kipup"));
            // Still dizzy (a broken stun gauge): it gets up into the slump, not its guard.
            var end = After(f, total - f.GetUpFrame);
            if (keys.Count == 0) return Pose.Blend(LyingAs(f.FaceDown), end, Pose.Ease((f.GetUpFrame + 1) * 1000 / total));
            return MoveTimeline.Segment(total, keys, end).At(f.GetUpFrame, entry ?? LyingAs(f.FaceDown));
        }

        /// <summary>
        /// Rolling away (Chan, Dec 2026: tucked into a ball, a somersault onto the feet): "roll.back@p" rolling away from the
        /// opponent, "roll.forward@p" toward them, each turned (the whole figure's yaw) so it rolls the way the stick held, and
        /// on into the stance. Without keys, the old corkscrew along the floor.
        /// </summary>
        private Pose Roll(Fighter f, Pose? entry)
        {
            int total = Math.Max(1, f.GetUpTotalFrames);
            bool forward = f.RollForward > 0 && f.RollForward >= Math.Abs(f.RollRight) && HasTimeline("roll.forward");
            var keys = TimelineKeys(Facing(f.FaceDown, forward ? "roll.forward" : "roll.back"));
            if (keys.Count == 0)
            {
                // Rolling away: the figure lying down corkscrews round its own length, one and a half turns.
                var lying = Lying;
                int corkscrew = 540 * (f.GetUpFrame + 1) / total % 360;
                return lying.With(Joint.Hips, lying.Pitch(Joint.Hips), corkscrew, lying.Roll(Joint.Hips));
            }
            int turn = RollTurn(f.RollForward, f.RollRight, forward);
            return MoveTimeline.Segment(total, Turned(keys, turn), Stance).At(f.GetUpFrame, entry ?? LyingAs(f.FaceDown));
        }

        /// <summary>
        /// How far (degrees, plus to the figure's left) a roll's keys turn from the way they were posed (straight back, or
        /// straight forward) to roll the way the stick held (<paramref name="forward"/>, <paramref name="right"/>).
        /// </summary>
        public static int RollTurn(int forward, int right, bool posedForward)
        {
            if (forward == 0 && right == 0) return 0;
            double a = posedForward ? -Math.Atan2(right, forward) : Math.Atan2(right, -forward);
            int t = (int)Math.Round(a * 180 / Math.PI);
            return t >= 180 ? t - 360 : t < -180 ? t + 360 : t;
        }

        /// <summary>The keys with the whole figure's yaw turned <paramref name="turn"/> degrees (plus to its left).</summary>
        private static IReadOnlyList<MoveKey> Turned(IReadOnlyList<MoveKey> keys, int turn)
        {
            if (turn == 0) return keys;
            var turned = new MoveKey[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                var p = keys[i].Pose;
                int yaw = p.Yaw(Joint.Body) + turn;
                while (yaw > 180) yaw -= 360;
                while (yaw <= -180) yaw += 360;
                turned[i] = new MoveKey(p.WithBody(p.Pitch(Joint.Body), yaw, p.Roll(Joint.Body)), keys[i].Phase, keys[i].Percent);
            }
            return turned;
        }

        /// <summary>The keys mirrored left for right (a hit reaction to a blow from the attacker's left).</summary>
        private static IReadOnlyList<MoveKey> Mirrored(IReadOnlyList<MoveKey> keys)
        {
            var mirrored = new MoveKey[keys.Count];
            for (int i = 0; i < keys.Count; i++) mirrored[i] = new MoveKey(keys[i].Pose.Mirrored(), keys[i].Phase, keys[i].Percent);
            return mirrored;
        }

        /// <summary>
        /// The hit reaction's name for a hit at <paramref name="height"/>, <paramref name="weight"/> and <paramref name="side"/>:
        /// "react.&lt;high|mid|low&gt;.&lt;light|medium|heavy&gt;.&lt;side|middle&gt;" (energy counts as medium).
        /// </summary>
        public static string ReactionName(HitHeight height, Weight weight, HitSide side)
        {
            string h = height == HitHeight.High ? "high" : height == HitHeight.Low ? "low" : "mid";
            string w = weight == Weight.Light ? "light" : weight == Weight.Heavy ? "heavy" : "medium";
            return ReactPrefix + h + "." + w + "." + (side == HitSide.Middle ? "middle" : "side");
        }

        /// <summary>
        /// Reeling from a hit (Chan, Dec 2026; look only): its reaction snaps in on the hit and plays over the hitstun, easing
        /// back into the stance (<see cref="ReactionLine"/>). Slammed into a wall: "wall@p" from that frame. A push of pushback_min or more:
        /// "pushback@p", the stumble back. Else the reaction for the hit's height, weight and side (mirrored for the attacker's
        /// left). Without keys for it, "hitstun.&lt;height&gt;" held.
        /// </summary>
        private Pose Reaction(Fighter f, Pose? entry, int tail)
        {
            var line = ReactionLine(f, entry, tail, out var from, out int frame);
            return line == null ? HeldReaction(f) : line.At(frame, from);
        }

        /// <summary>A reaction with no timeline: the stumble of a broken poise, or the height's reel, held.</summary>
        private Pose HeldReaction(Fighter f) => (f.LastHitStumbled ? Find("stumble") : null) ?? Reeling(f.LastHitHeight);

        /// <summary>
        /// The reaction playing on a fighter in hitstun, the pose it started from and the frame it is on; null if it just holds a
        /// pose. It reaches the stance <paramref name="tail"/> frames after the hitstun, so the arms ease back instead of
        /// snapping; dizzy once it's over (<see cref="Fighter.IsStunDizzy"/>), it sinks into the dizzy's slump instead.
        /// </summary>
        public MoveTimeline? ReactionLine(Fighter f, Pose? entry, int tail, out Pose from, out int frame)
        {
            int total = Math.Max(1, f.StunTotalFrames);
            from = entry ?? Stance;
            frame = f.StunTotalFrames - f.StunFramesLeft;
            if (f.LastHitStumbled) return null;
            var end = After(f, f.StunFramesLeft);
            var hit = HitLine(f, total, tail, end);
            if (f.WallFrame < 0 || !HasTimeline("wall") || frame < f.WallFrame) return hit;
            if (f.WallFrame > 0) from = hit == null ? Reeling(f.LastHitHeight) : hit.At(f.WallFrame - 1, from);
            var keys = TimelineKeys("wall");
            if (f.LastHitSide == HitSide.Left) keys = Mirrored(keys);
            frame -= f.WallFrame;
            return MoveTimeline.Segment(Math.Max(1, total - f.WallFrame), keys, end, tail);
        }

        /// <summary>
        /// How far into a stagger the feet are back in the stance from the move it broke, in percent: parried (a kick's foot has
        /// to come down), and clashed (a low stance rises slowly).
        /// </summary>
        public const int ParriedFeetPercent = 30, ClashedFeetPercent = 50;

        /// <summary>The most the waist turns to bring the chest round to the front in a stagger, in degrees.</summary>
        private const int StaggerWaistTurn = 40;

        /// <summary>
        /// Staggered (Chan, 2026-12-26: perfectly parried or clashed it rocked back and forth like a tumbler): "parried@p" or
        /// "clashed@p" over the stagger and <paramref name="tail"/> frames on into the stance. Only the waist up reels: the feet
        /// step from the move that was stopped into the fighter's own stance and stay there. Null without keys for it.
        /// </summary>
        public MoveTimeline? StaggerLine(Fighter f, Pose? entry, int tail, out Pose from, out int frame)
        {
            from = entry ?? Stance;
            frame = f.StunTotalFrames - f.StunFramesLeft;
            var keys = TimelineKeys(f.WasParried ? "parried" : "clashed");
            if (keys.Count == 0) return null;
            if (f.StoppedStrikeSide == HitSide.Left) keys = Mirrored(keys);
            int feet = f.WasParried ? ParriedFeetPercent : ClashedFeetPercent;
            var own = new MoveKey[keys.Count];
            for (int i = 0; i < own.Length; i++)
                own[i] = new MoveKey(OnFeetOf(keys[i].Pose, Pose.Blend(from, Stance, Math.Min(1000, keys[i].Percent * 1000 / feet))), keys[i].Phase, keys[i].Percent);
            return MoveTimeline.Segment(Math.Max(1, f.StunTotalFrames), own, After(f, f.StunFramesLeft), tail);
        }

        /// <summary>
        /// The waist-up <paramref name="p"/> (posed with the hips square to the opponent) on the legs and hips of <paramref name="feet"/>:
        /// its lean stays toward or away from the opponent however far the hips are turned, the waist turns the chest back to where
        /// it was posed as far as it can, and the head keeps looking where it did.
        /// </summary>
        private static Pose OnFeetOf(Pose p, Pose feet)
        {
            int hips = feet.Yaw(Joint.Hips);
            double a = hips * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            int pitch = (int)Math.Round(p.Pitch(Joint.Hips) * cos - p.Roll(Joint.Hips) * sin);
            int roll = (int)Math.Round(p.Pitch(Joint.Hips) * sin + p.Roll(Joint.Hips) * cos);
            int chest = Math.Max(-StaggerWaistTurn, Math.Min(StaggerWaistTurn, p.Yaw(Joint.Chest) - hips));
            int head = Math.Max(-70, Math.Min(70, p.Yaw(Joint.Chest) + p.Yaw(Joint.Head) - hips - chest));
            return p.WithLegsOf(feet).With(Joint.Hips, pitch, hips, roll)
                .With(Joint.Chest, p.Pitch(Joint.Chest), chest, p.Roll(Joint.Chest))
                .With(Joint.Head, p.Pitch(Joint.Head), head, p.Roll(Joint.Head))
                .WithBody(feet.Pitch(Joint.Body), feet.Yaw(Joint.Body), feet.Roll(Joint.Body));
        }

        /// <summary>
        /// The blow that breaks a stun gauge (Chan, 2026-12-26; look only): the frames its own reel ("stunbreak@p") takes before the head shake.
        /// The rules' ticks: the slowdown (feel.csv stun_break) plays the first of them slowed.
        /// </summary>
        public const int StunBreakFrames = 38;

        /// <summary>True if the sheet has the stun break's own reel, and the head shake it runs into.</summary>
        public bool HasStunBreak => HasDizzy && HasTimeline("stunbreak");

        /// <summary>
        /// <paramref name="since"/> frames after the blow that broke the stun gauge: from pose <paramref name="from"/> through the
        /// "stunbreak@p" keys (<paramref name="mirrored"/> for a blow from the attacker's left) into the dizzy's slump, then the head shake.
        /// </summary>
        public Pose StunBreak(Pose from, int since, bool mirrored)
        {
            if (since >= StunBreakFrames) return Cycle(_dizzy, ((since - StunBreakFrames) * 1000 / DizzyCycleFrames + SlumpPermille) % 1000)!;
            var keys = TimelineKeys("stunbreak");
            return MoveTimeline.Segment(StunBreakFrames, mirrored ? Mirrored(keys) : keys, Slump).At(since, from);
        }

        private MoveTimeline? HitLine(Fighter f, int total, int tail, Pose end)
        {
            var keys = f.LastHitPushedBack && HasTimeline("pushback")
                ? TimelineKeys("pushback")
                : TimelineKeys(ReactionName(f.LastHitHeight, f.LastHitWeight, f.LastHitSide));
            if (keys.Count == 0) return null;
            // Dizzy next: the push-back never catches its balance (its last key raises the guard again), it just sinks.
            if (keys == TimelineKeys("pushback") && keys.Count > 1 && !ReferenceEquals(end, Stance)) keys = keys.Take(keys.Count - 1).ToArray();
            if (f.LastHitSide == HitSide.Left) keys = Mirrored(keys);
            return MoveTimeline.Segment(total, keys, end, tail);
        }

        /// <summary>
        /// What a fighter settles into once whatever holds it is over, <paramref name="left"/> frames from now: the stance, or the
        /// dizzy's slump if its stun gauge is broken and time will still be left.
        /// </summary>
        private Pose After(Fighter f, int left) => HasDizzy && f.DizzyFramesLeft > left ? Slump : Stance;

        /// <summary>A grab break-out (Chan): a quick step back ("step") and straight into the stance, over the recoil.</summary>
        private Pose StepBack(Fighter f, Pose? entry)
        {
            int total = Math.Max(1, f.StunTotalFrames);
            var keys = new[] { new MoveKey(Base("step"), MovePhase.Strike, 40) };
            return MoveTimeline.Segment(total, keys, Stance).At(total - f.StunFramesLeft, entry ?? Stance);
        }

        /// <summary>
        /// The pose on frame <paramref name="frame"/> of a move (see <see cref="MoveTimeline"/>), a dash flying <paramref name="way"/>,
        /// played left for right if <paramref name="mirrored"/>.
        /// </summary>
        public Pose MovePose(Technique t, int frame, Pose? entry = null, DashWay way = default, bool mirrored = false) =>
            TimelineOf(t, way, mirrored).At(frame, entry ?? Stance);
    }
}
