using System;
using System.Collections.Generic;
using System.Linq;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Fighters
{
    /// <summary>
    /// What technique sits on each of the 8 slots. Any technique can go on any slot,
    /// whatever its category, and a slot can be empty. The same technique on two slots
    /// is allowed. In a run, unlocked techniques are what the player picks from.
    ///
    /// The later hits of a string (罗汉拳 2 to 4) don't sit on slots: pressing the first hit's
    /// slot again in its chain window plays them, and <see cref="Book"/> is where they are found.
    /// </summary>
    public sealed class Loadout
    {
        private readonly Technique?[] _slots = new Technique?[Slots.Count];
        /// <summary>Skill levels taken, by the id of the move on the slot.</summary>
        private readonly Dictionary<string, List<SkillOption>> _picks = new Dictionary<string, List<SkillOption>>(StringComparer.Ordinal);
        /// <summary>The upgraded copy of each hit a level changes, by hit id.</summary>
        private readonly Dictionary<string, Technique> _upgraded = new Dictionary<string, Technique>(StringComparer.Ordinal);
        /// <summary>The 窍门 knacks found this run, in the order found.</summary>
        private readonly List<Knack> _knacks = new List<Knack>();

        /// <param name="book">Where string follow-ups are looked up. Needed as soon as a technique with a next hit is chained; chaining without it throws.</param>
        public Loadout(TechniqueBook? book = null) => Book = book;

        /// <summary>Every technique the game knows, for finding the next hit of a string. May be null.</summary>
        public TechniqueBook? Book { get; }

        public Technique? this[Slot slot] => _slots[Index(slot)];

        public void Assign(Slot slot, Technique technique)
        {
            if (technique == null) throw new ArgumentNullException(nameof(technique), "use Clear to empty a slot");
            _slots[Index(slot)] = technique;
        }

        public void Clear(Slot slot) => _slots[Index(slot)] = null;

        /// <summary>Exchange what two slots hold, for example moving parry from L1 to ○.</summary>
        public void Swap(Slot a, Slot b)
        {
            int i = Index(a), j = Index(b);
            var t = _slots[i];
            _slots[i] = _slots[j];
            _slots[j] = t;
        }

        public bool IsEmpty(Slot slot) => this[slot] == null;

        /// <summary>
        /// Put <paramref name="with"/> on every slot that holds <paramref name="old"/> (the pause menu's swap between a category's
        /// two moves). False if no slot held it.
        /// </summary>
        public bool Replace(Technique old, Technique with)
        {
            if (old == null) throw new ArgumentNullException(nameof(old));
            if (with == null) throw new ArgumentNullException(nameof(with));
            bool any = false;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != old) continue;
                _slots[i] = with;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// The skill levels taken on <paramref name="move"/> (the move on a slot), Lv1 first. They cover every hit of its string
        /// and stay with the move, whichever slot it sits on.
        /// </summary>
        public IReadOnlyList<SkillOption> PicksOf(Technique move) =>
            _picks.TryGetValue((move ?? throw new ArgumentNullException(nameof(move))).Id, out var p) ? p : (IReadOnlyList<SkillOption>)Array.Empty<SkillOption>();

        /// <summary>The level <paramref name="move"/> has reached (0 = none taken).</summary>
        public int LevelOf(Technique move) => PicksOf(move).Count;

        /// <summary>
        /// Take <paramref name="option"/>, the next level of <paramref name="move"/>: from now on this loadout's fighter plays the
        /// upgraded hits (<see cref="Effective"/>).
        /// </summary>
        public void AddPick(Technique move, SkillOption option)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (option == null) throw new ArgumentNullException(nameof(option));
            if (option.MoveId != move.Id) throw new ArgumentException($"{option.Label} belongs to {option.MoveId}, not {move.Id}", nameof(option));
            if (option.Level != LevelOf(move) + 1) throw new ArgumentException($"{move.Id} is at Lv{LevelOf(move)}: its next level is {LevelOf(move) + 1}, not {option.Level}", nameof(option));
            if (!_picks.TryGetValue(move.Id, out var picks)) _picks[move.Id] = picks = new List<SkillOption>();
            picks.Add(option);
            var effects = picks.SelectMany(p => p.Effects).ToList();
            foreach (var hit in Book != null ? Book.HitsOf(move) : new[] { move })
            {
                var mine = effects.Where(e => e.Hit == null || e.Hit == hit.Id).ToList();
                if (mine.Count == 0) _upgraded.Remove(hit.Id);
                else _upgraded[hit.Id] = TechniqueUpgrades.Apply(hit, mine);
            }
        }

        /// <summary>
        /// Take back every skill level of <paramref name="move"/> (practice, Chan: to try the levels one build at a time): its
        /// hits play as the sheet has them again.
        /// </summary>
        public void ClearPicks(Technique move)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            _picks.Remove(move.Id);
            foreach (var hit in Book != null ? Book.HitsOf(move) : new[] { move }) _upgraded.Remove(hit.Id);
        }

        /// <summary>
        /// The hit this loadout's fighter actually plays for <paramref name="hit"/>: its skill-level copy (more damage, cheaper,
        /// longer reach ...) or the sheet's technique when no level changes it.
        /// </summary>
        public Technique Effective(Technique hit) =>
            _upgraded.TryGetValue((hit ?? throw new ArgumentNullException(nameof(hit))).Id, out var t) ? t : hit;

        /// <summary>
        /// The hit a chain from a hit numbered <paramref name="after"/> goes into when <paramref name="slot"/> is pressed: the first
        /// with a higher number in that move's string as this fighter's skill levels made it (Chan, 2026-12-23: a level's extra
        /// last hit, 罗汉拳's 5th or 虎形拳's 4th, is reached from any move's chain like every other hit). Null if none has.
        /// </summary>
        public Technique? ChainEntry(Slot slot, int after)
        {
            var move = this[slot];
            return move == null || Book == null ? null
                : Effective(move).ChainEntryAfter(after, id => Book.Find(id) is { } hit ? Effective(hit) : null);
        }

        /// <summary>The 窍门 knacks this loadout's fighter has (a run's, found at Awakening doors; a new run starts with none).</summary>
        public IReadOnlyList<Knack> Knacks => _knacks;

        /// <summary>The knack <paramref name="id"/> (<see cref="KnackIds"/>) if this loadout's fighter has it, else null.</summary>
        public Knack? KnackOf(string id) => _knacks.FirstOrDefault(k => k.Id == id);

        public bool HasKnack(string id) => KnackOf(id) != null;

        /// <summary>Take <paramref name="knack"/> for good (this run). Each knack once.</summary>
        public void AddKnack(Knack knack)
        {
            if (knack == null) throw new ArgumentNullException(nameof(knack));
            if (HasKnack(knack.Id)) throw new ArgumentException($"already has {knack.Id}", nameof(knack));
            _knacks.Add(knack);
        }

        private static int Index(Slot slot)
        {
            if (!Slots.IsValid(slot)) throw new ArgumentOutOfRangeException(nameof(slot), slot, "not one of the 8 slots");
            return (int)slot;
        }
    }
}
