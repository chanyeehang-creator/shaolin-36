using System;
using System.Collections.Generic;
using System.Linq;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Data
{
    /// <summary>One press of a command: the button, held or not, with the stick or not.</summary>
    public readonly struct CommandPress
    {
        public CommandPress(Slot slot, bool hold = false, CommandStick stick = CommandStick.None)
        {
            Slot = slot;
            Hold = hold;
            Stick = stick;
        }

        public Slot Slot { get; }
        public bool Hold { get; }
        public CommandStick Stick { get; }
    }

    /// <summary>Where the stick is held for a press.</summary>
    public enum CommandStick { None, Forward, Side, Back }

    /// <summary>What a command's hits do beyond striking (Chan, 2026-12-23: only a special effect gets a note).</summary>
    public enum CommandEffect
    {
        Knockdown, Sweep, Stagger, FarPush, Unblockable, Seal, Cripple, Heal, Buff, DoubleJump, DiveKick, Guards, Blind, FallForward,
    }

    /// <summary>One line of a move's command list: the presses, or another way to press the same (虎鹤双形: X, Y or Y, X).</summary>
    public sealed class Command
    {
        public Command(IReadOnlyList<CommandPress> presses, IReadOnlyList<CommandEffect> effects, IReadOnlyList<CommandPress>? or = null)
        {
            Presses = presses;
            Effects = effects;
            Or = or ?? Array.Empty<CommandPress>();
        }

        public IReadOnlyList<CommandPress> Presses { get; }

        /// <summary>The other way round, or empty.</summary>
        public IReadOnlyList<CommandPress> Or { get; }

        public IReadOnlyList<CommandEffect> Effects { get; }

        /// <summary>As text, for tests and the practice menu: "□, □, □ (hold)", "↑ + □", "□, △ or △, □".</summary>
        public string Text(Func<Slot, string> button)
        {
            string One(CommandPress p) =>
                (p.Stick == CommandStick.Forward ? "↑ + " : p.Stick == CommandStick.Side ? "←/→ + " : p.Stick == CommandStick.Back ? "↓ + " : "") + button(p.Slot) + (p.Hold ? " (hold)" : "");
            string All(IReadOnlyList<CommandPress> list) => string.Join(", ", list.Select(One));
            return All(Presses) + (Or.Count > 0 ? " or " + All(Or) : "");
        }
    }

    /// <summary>
    /// A move's command list (Chan, 2026-12-23): how to press it, nothing named and no word on what links to what. Read from the
    /// sheets, so a new hit or level shows by itself: the plain string first, then a line for each input a skill level you have
    /// adds (a hold, a stick, another hit), then the finisher it shares with another move on your buttons.
    /// </summary>
    public static class CommandList
    {
        /// <summary>A hit that pushes at least this far says so, in cm.</summary>
        public const int FarPushCm = 200;

        /// <summary>The commands of the move on <paramref name="slot"/> of <paramref name="you"/>, or none if it is empty.</summary>
        public static List<Command> Of(Loadout you, Slot slot)
        {
            var list = new List<Command>();
            var move = you[slot];
            var book = you.Book;
            if (move == null || book == null) return list;
            var first = you.Effective(move);
            // The plain string: the sheet's own, without the hits a level adds.
            var plain = PlainString(book, move);
            Add(list, plain.Select(t => you.Effective(t)).ToList(), slot, first.IsGuard);
            Extras(list, you, book, plain.Where(t => t.HasCharge).Select(t => (t.Id, t.Charge, "charge")), plain, slot);
            foreach (var pick in you.PicksOf(move))
                Extras(list, you, book, pick.Effects.Where(e => e.IsLink).Select(e => (e.Hit ?? move.Id, e.Link, e.Key)), plain, slot);
            var level = first.Level;
            if (level.DashTwice || level.DoubleJump || level.DiveKick)
                list.Add(new Command(new[] { new CommandPress(slot), new CommandPress(slot) },
                    level.DoubleJump ? new[] { CommandEffect.DoubleJump } : level.DiveKick ? new[] { CommandEffect.DiveKick } : Array.Empty<CommandEffect>()));
            foreach (var other in Slots.All)
            {
                var with = you[other];
                var mix = with == null || other == slot ? null : book.MixOf(move.Id, with.Id);
                if (mix == null) continue;
                var here = new CommandPress(slot);
                var there = new CommandPress(other);
                list.Add(new Command(new[] { here, there }, Effects(you.Effective(LastOfPress(book, mix))), new[] { there, here }));
            }
            return list;
        }

        private static List<Technique> PlainString(TechniqueBook book, Technique move)
        {
            var hits = new List<Technique>();
            for (Technique? t = move; t != null && !hits.Contains(t) && !t.IsUpgradeHit; t = t.HasNext ? book.Find(t.Next) : null) hits.Add(t);
            return hits;
        }

        private static void Add(List<Command> list, List<Technique> hits, Slot slot, bool hold)
        {
            var presses = new List<CommandPress>();
            for (int i = 0; i < hits.Count; i++)
            {
                if (i > 0 && hits[i - 1].AutoChain) continue;
                presses.Add(new CommandPress(slot, hold && i == 0));
            }
            // A grab that strikes while it holds: the grab, then a tap for each strike.
            for (int i = 0; i < hits[0].GrabHits; i++) presses.Add(new CommandPress(slot));
            list.Add(new Command(presses, Effects(hits[hits.Count - 1])));
        }

        /// <summary>One line for each hit (<c>from</c>, <c>to</c>) links in: the presses up to it, then its own.</summary>
        private static void Extras(List<Command> list, Loadout you, TechniqueBook book, IEnumerable<(string from, string to, string how)> links,
            List<Technique> plain, Slot slot)
        {
            var seen = new HashSet<string>();
            foreach (var (from, to, how) in links)
            {
                int at = plain.FindIndex(t => t.Id == from);
                var hit = book.Find(to);
                // From a hit that isn't in the plain string (虎形拳 Lv4 after a level's own sweep): the same presses, not listed twice.
                if (at < 0 || hit == null || !seen.Add(to)) continue;
                var presses = new List<CommandPress>();
                int before = how == "next" ? at + 1 : at;
                for (int i = 0; i < before; i++) presses.Add(new CommandPress(slot));
                presses.Add(new CommandPress(slot, how == "charge",
                    how == "forward" ? CommandStick.Forward : how == "sideways" ? CommandStick.Side : how == "back" ? CommandStick.Back : CommandStick.None));
                // The level's own next hits that take a press of their own (虎形拳 Lv3 B's second sweep).
                var last = LastOfPress(book, hit);
                while (last.HasNext && book.Find(last.Next) is { IsUpgradeHit: true } more)
                {
                    presses.Add(new CommandPress(slot));
                    last = LastOfPress(book, more);
                }
                list.Add(new Command(presses, Effects(you.Effective(last))));
            }
        }

        /// <summary>The last hit one press plays (a triple palm's third).</summary>
        private static Technique LastOfPress(TechniqueBook book, Technique hit)
        {
            var t = hit;
            for (int i = 0; i < 10 && t.AutoChain && t.HasNext && book.Find(t.Next) is { } next; i++) t = next;
            return t;
        }

        /// <summary>The special effects of a command's last hit.</summary>
        private static List<CommandEffect> Effects(Technique t)
        {
            var list = new List<CommandEffect>();
            void If(bool on, CommandEffect e) { if (on) list.Add(e); }
            If(t.Knockdown, CommandEffect.Knockdown);
            If(t.Sweep, CommandEffect.Sweep);
            If(t.Level.StaggerFrames > 0, CommandEffect.Stagger);
            If(t.KnockbackCm >= FarPushCm, CommandEffect.FarPush);
            If(t.Level.Unblockable, CommandEffect.Unblockable);
            If(t.StrikeGuardAngle > 0, CommandEffect.Guards);
            If(t.Level.BlindFrames > 0, CommandEffect.Blind);
            If(t.FallForward, CommandEffect.FallForward);
            If(t.SealFrames > 0, CommandEffect.Seal);
            If(t.CrippleFrames > 0, CommandEffect.Cripple);
            If(t.Heal > 0, CommandEffect.Heal);
            If(t.IsBuff, CommandEffect.Buff);
            return list;
        }
    }
}
