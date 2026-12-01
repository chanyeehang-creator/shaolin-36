using System;
using System.Collections.Generic;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// What a skill option (upgrades.csv) can change on a hit, and how: each effect key below makes an upgraded copy of the
    /// technique for the fighter who has the level. The sheet's techniques never change. Percentages round half up.
    /// </summary>
    public static class TechniqueUpgrades
    {
        /// <summary>Every effect key the sheet may use.</summary>
        public static readonly IReadOnlyCollection<string> Keys = new HashSet<string>(StringComparer.Ordinal)
        {
            "damage_pct", "stamina_pct", "qi_cost", "reach_pct", "knockback_pct", "lunge_pct", "advance_pct", "dash_pct",
            "startup_pct", "active_pct", "heal_pct", "seal_pct", "invincible_pct", "invincible_startup", "knockdown",
            "evade_cancel", "buff_damage_add", "buff_frames_add", "block_through_pct", "block_stamina_pct",
        };

        /// <summary>The keys that switch something on (1) or off (0).</summary>
        public static readonly IReadOnlyCollection<string> Switches = new HashSet<string>(StringComparer.Ordinal)
        {
            "invincible_startup", "knockdown", "evade_cancel",
        };

        /// <summary>A copy of <paramref name="t"/> with <paramref name="effects"/> applied in order (keys not in <see cref="Keys"/> throw).</summary>
        public static Technique Apply(Technique t, IEnumerable<UpgradeEffect> effects)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            int damage = t.Damage, stamina = t.StaminaCost, qi = t.QiCost, reach = t.ReachCm, knockback = t.KnockbackCm;
            int lunge = t.LungeCm, advance = t.AdvanceCm, dash = t.DashCm, startup = t.StartupFrames, active = t.ActiveFrames;
            int heal = t.Heal, seal = t.SealFrames, invincible = t.InvincibleFrames, buffDamage = t.BuffDamagePct, buffFrames = t.BuffFrames;
            int blockThrough = t.BlockThroughPct, blockStamina = t.BlockStaminaPct;
            bool knockdown = t.Knockdown, evadeCancel = t.EvadeCancel;
            foreach (var e in effects)
            {
                int v = e.Value;
                switch (e.Key)
                {
                    case "damage_pct": damage = Pct(damage, v); break;
                    // A move that cost stamina never becomes free.
                    case "stamina_pct": stamina = stamina > 0 ? Math.Max(1, Pct(stamina, v)) : 0; break;
                    case "qi_cost": qi = v; break;
                    case "reach_pct": reach = Pct(reach, v); break;
                    case "knockback_pct": knockback = Pct(knockback, v); break;
                    case "lunge_pct": lunge = Pct(lunge, v); break;
                    case "advance_pct": advance = Pct(advance, v); break;
                    case "dash_pct": dash = Pct(dash, v); break;
                    case "startup_pct": startup = Math.Max(1, Pct(startup, v)); break;
                    case "active_pct": active = Math.Max(1, Pct(active, v)); break;
                    case "heal_pct": heal = Pct(heal, v); break;
                    case "seal_pct": seal = Pct(seal, v); break;
                    case "invincible_pct": invincible = Pct(invincible, v); break;
                    // Invincible all through the wind-up, until the hit comes out (Chan: "i-frame on startup until hit").
                    case "invincible_startup": if (v != 0) invincible = Math.Max(invincible, startup); break;
                    case "knockdown": knockdown = v != 0; break;
                    case "evade_cancel": evadeCancel = v != 0; break;
                    case "buff_damage_add": buffDamage += v; break;
                    case "buff_frames_add": buffFrames += v; break;
                    case "block_through_pct": blockThrough = Pct(blockThrough, v); break;
                    case "block_stamina_pct": blockStamina = Pct(blockStamina, v); break;
                    default: throw new ArgumentException($"'{e.Key}' is not a skill effect", nameof(effects));
                }
            }

            // The same limits techniques.csv puts on a row, for the numbers a level can change.
            void Fail(string why) => throw new ArgumentException($"{t.Id} upgraded: {why}", nameof(effects));
            if (t.ClashWindowFrames > startup) Fail($"'clash_window' ({t.ClashWindowFrames}) longer than 'startup' ({startup})");
            if (t.EarlyBlockFrames + t.PerfectParryFrames > active)
                Fail($"'early_block' + 'perfect_parry' ({t.EarlyBlockFrames} + {t.PerfectParryFrames}) longer than 'active' ({active})");
            if (t.HitRecoveryFrames > 0 && t.HitRecoveryFrames >= active + t.RecoveryFrames)
                Fail($"'hit_recovery' ({t.HitRecoveryFrames}) not shorter than 'active' + 'recovery' ({active + t.RecoveryFrames})");
            if (invincible > startup + active + t.RecoveryFrames) Fail($"'invincible' ({invincible}) longer than the whole move");
            if (knockback > TechniqueCsv.MaxKnockback) Fail($"'knockback' ({knockback}) over {TechniqueCsv.MaxKnockback} cm");
            if (advance > TechniqueCsv.MaxAdvance) Fail($"'advance' ({advance}) over {TechniqueCsv.MaxAdvance} cm");
            if (dash > TechniqueCsv.MaxDash || lunge > TechniqueCsv.MaxDash) Fail($"'dash' or 'lunge' over {TechniqueCsv.MaxDash} cm");
            if (seal > TechniqueCsv.MaxSeal) Fail($"'seal' ({seal}) over {TechniqueCsv.MaxSeal} frames");
            if (heal > TechniqueCsv.MaxHeal) Fail($"'heal' ({heal}) over {TechniqueCsv.MaxHeal} HP");
            if (knockdown && t.ReachCm == 0) Fail("'knockdown' on a move that never hits");
            if (evadeCancel && t.RecoveryFrames == 0) Fail("'evade_cancel' on a move with no recovery");

            var copy = new Technique(
                t.Id, t.Name, t.Category, t.Weight, t.IsWeapon,
                startup, active, t.RecoveryFrames, t.ClashWindowFrames, t.PerfectClashFrames,
                stamina, qi, damage, t.Clashable,
                hitstunFrames: t.HitstunFrames,
                reachCm: reach,
                next: t.Next,
                chainWindowFrames: t.ChainWindowFrames,
                perfectParryFrames: t.PerfectParryFrames,
                empowerQi: t.EmpowerQi,
                empowerDamagePct: t.EmpowerDamagePct,
                empowerArmor: t.EmpowerArmor,
                knockbackCm: knockback,
                hitAngle: t.HitAngle,
                advanceCm: advance,
                dashCm: dash,
                invincibleFrames: invincible,
                canEscape: t.CanEscape,
                sealFrames: seal,
                heal: heal,
                lungeCm: lunge,
                holdFrames: t.HoldFrames,
                knockdown: knockdown,
                hitsDown: t.HitsDown,
                earlyBlockFrames: t.EarlyBlockFrames,
                hitRecoveryFrames: t.HitRecoveryFrames,
                jump: t.Jump,
                crippleFrames: t.CrippleFrames,
                autoChain: t.AutoChain,
                guard: t.Guard,
                grabHits: t.GrabHits,
                buffFrames: buffFrames,
                buffDamagePct: buffDamage,
                lungeStops: t.LungeStops,
                recoveryAdvanceCm: t.RecoveryAdvanceCm,
                evadeCancel: evadeCancel,
                holdDistanceCm: t.HoldDistanceCm,
                breakFrames: t.BreakFrames,
                holdDragCm: t.HoldDragCm,
                dragFrom: t.DragFrom,
                dodgeWindowPct: t.DodgeWindowPct);
            copy.BlockThroughPct = blockThrough;
            copy.BlockStaminaPct = blockStamina;
            return copy;
        }

        private static int Pct(int value, int pct) => (value * pct + 50) / 100;
    }
}
