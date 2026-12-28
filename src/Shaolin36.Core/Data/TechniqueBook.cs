using System;
using System.Collections.Generic;
using System.Linq;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// Every technique the game knows, looked up by id. A fighter uses it to find the next
    /// hit of a string (<see cref="Technique.Next"/>), which sits on no slot of its own.
    /// </summary>
    public sealed class TechniqueBook
    {
        private readonly Dictionary<string, Technique> _byId = new Dictionary<string, Technique>(StringComparer.Ordinal);

        public TechniqueBook(IEnumerable<Technique> techniques)
        {
            if (techniques == null) throw new ArgumentNullException(nameof(techniques));
            foreach (var t in techniques)
            {
                if (_byId.ContainsKey(t.Id)) throw new ArgumentException($"two techniques have the id '{t.Id}'", nameof(techniques));
                _byId[t.Id] = t;
                _order.Add(t);
            }
        }

        private readonly List<Technique> _order = new List<Technique>();

        public int Count => _byId.Count;

        /// <summary>Every technique in the book.</summary>
        public IEnumerable<Technique> All => _byId.Values;

        /// <summary>
        /// Every move that can sit on a button (be learnt, taught, given to an enemy): everything but a later hit of a string, a
        /// jump's air moves, a hit only a skill level adds (<see cref="Technique.UpgradeOf"/>) and a finisher two moves share.
        /// </summary>
        public IEnumerable<Technique> Learnable
        {
            get
            {
                var followUps = new HashSet<string>(_byId.Values.SelectMany(t => t.FollowUps), StringComparer.Ordinal);
                return _byId.Values.Where(t => !followUps.Contains(t.Id) && !t.Air && !t.IsUpgradeHit && !t.IsMix && !t.EnemyOnly).ToList();
            }
        }

        /// <summary>
        /// True if <paramref name="id"/> is a later hit of a string, a jump's air move or a hit a skill level adds (never on a button).
        /// </summary>
        public bool IsFollowUp(string id) =>
            _byId.Values.Any(t => t.FollowUps.Contains(id)) || Find(id)?.Air == true || Find(id)?.IsUpgradeHit == true || Find(id)?.IsMix == true || Find(id)?.EnemyOnly == true;

        /// <summary>
        /// The finisher the moves <paramref name="a"/> and <paramref name="b"/> (as they sit on buttons) share, either way round
        /// (<see cref="Technique.MixOf"/>: 虎形拳 and 鹤形拳's 虎鹤双形), or null if they have none.
        /// </summary>
        public Technique? MixOf(string a, string b) =>
            a == b ? null : _order.FirstOrDefault(t => t.IsMix && t.MixOf.Contains(a) && t.MixOf.Contains(b));

        /// <summary>The technique with this id, or null if there is none.</summary>
        public Technique? Find(string id) => _byId.TryGetValue(id, out var t) ? t : null;

        /// <summary>
        /// Every hit of the move <paramref name="move"/> starts (its first hit): the string's hits in order, each followed by its
        /// charged version if it has one (扫堂腿); then each hit a skill level of it adds (<see cref="Technique.UpgradeOf"/>, in sheet
        /// order) and the hits after it not yet listed. Skill levels change all of these. A hit the book doesn't have ends a string.
        /// </summary>
        public IEnumerable<Technique> HitsOf(Technique move)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var starts = new List<Technique> { move };
            if (!move.IsUpgradeHit) starts.AddRange(_order.Where(t => t.UpgradeOf == move.Id));
            foreach (var start in starts)
                for (var hit = start; hit != null && seen.Add(hit.Id); hit = hit.HasNext ? Find(hit.Next) : null)
                {
                    yield return hit;
                    var charged = hit.HasCharge ? Find(hit.Charge) : null;
                    if (charged != null && seen.Add(charged.Id)) yield return charged;
                }
        }

        /// <summary>The next hit of <paramref name="technique"/>'s string, or null if it ends the string.</summary>
        public Technique? NextOf(Technique technique)
        {
            if (!technique.HasNext) return null;
            return Find(technique.Next)
                ?? throw new InvalidOperationException($"{technique.Id}: 'next' is '{technique.Next}', but the book has no technique with that id");
        }
    }
}
