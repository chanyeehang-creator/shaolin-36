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
        /// <summary>
        /// The effects written in Qi icons (such as qi_cost=1 or block_qi=0.3); their values come in tenths of an icon
        /// (<see cref="QiIcons"/>).
        /// </summary>
        public static readonly IReadOnlyCollection<string> QiKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "qi_cost", "hit_qi", "drain_qi", "block_qi", "just_dodge_qi",
        };

        /// <summary>Every effect key the sheet may use.</summary>
        public static readonly IReadOnlyCollection<string> Keys = new HashSet<string>(StringComparer.Ordinal)
        {
            // the hit's numbers
            "damage_pct", "stamina_pct", "qi_cost", "reach_pct", "knockback_pct", "lunge_pct", "advance_pct", "dash_pct",
            "startup_pct", "active_pct", "heal_pct", "seal_pct", "invincible_pct", "invincible_startup", "knockdown",
            "evade_cancel", "buff_damage_add", "buff_frames_add",
            // the move itself (LevelEffects)
            "armor", "light_armor", "ignore_grab", "speed_pct", "hitstun_pct", "unblockable", "damage_taken_pct", "empowered_reach_pct",
            // when it lands
            "qi_gain_pct", "hit_qi", "drain_stamina", "drain_qi", "drain_hp", "stagger_frames", "empowered_heal", "grab_refund",
            "down_damage_pct",
            // blocking and parrying with it
            "block_through_pct", "block_stamina_pct", "block_drain_stamina", "block_heal", "block_qi", "block_damage",
            "parry_stagger_add",
            // dodging with it, landing it
            "just_dodge", "just_dodge_qi", "just_dodge_stagger", "just_dodge_heal", "land_buff_frames", "land_buff_pct",
            // debuffs a landed hit puts on the defender
            "attack_down", "defense_down", "no_grab", "seal_neigong", "petrify", "blind",
            // when a 炼气 channel finishes
            "heal_cleanse", "heal_armor", "heal_haste", "buff_stamina_pct", "exhausted_use",
            // new actions
            "dash_twice", "double_jump", "dive_kick", "guard_walk", "guard_parry", "channel_cancel", "buff_wave",
            // Chan's 罗汉拳 rework: more stun, a charge frame, and hits a level links in (Links)
            "stun_pct", "charge_at", "next", "charge", "forward", "sideways", "back",
            // Chan's 鹤形拳 levels: what holding its ready stance gives back
            "stance_qi_frames", "stance_heal_frames",
        };

        /// <summary>
        /// The keys that link a hit in (Chan's 罗汉拳 rework): key@hit=<technique id> sets that hit's next hit (a 5th hit), its charged
        /// version (charge; with charge_at for the frame it starts on), or what it becomes from a press with the stick held toward
        /// the opponent (forward), away from it (back) or to the side (sideways). The hit linked in is one of the move's own (techniques.csv upgrade_of).
        /// </summary>
        public static readonly IReadOnlyCollection<string> Links = new HashSet<string>(StringComparer.Ordinal)
        {
            "next", "charge", "forward", "sideways", "back",
        };

        /// <summary>The keys that switch something on (1) or off (0).</summary>
        public static readonly IReadOnlyCollection<string> Switches = new HashSet<string>(StringComparer.Ordinal)
        {
            "invincible_startup", "knockdown", "evade_cancel", "armor", "light_armor", "ignore_grab", "unblockable", "grab_refund", "just_dodge",
            "petrify", "heal_cleanse", "exhausted_use",
            "dash_twice", "double_jump", "dive_kick", "guard_walk", "guard_parry", "channel_cancel", "buff_wave",
        };

        /// <summary>
        /// A copy of <paramref name="t"/> with <paramref name="effects"/> applied in order. Throws ArgumentException for a key not
        /// in <see cref="Keys"/>, or a copy techniques.csv wouldn't accept (a number past its limits, an effect the move can't use).
        /// </summary>
        public static Technique Apply(Technique t, IEnumerable<UpgradeEffect> effects) =>
            Apply(t, effects, t?.ClashWindowFrames ?? 0, t?.PerfectClashFrames ?? 0);

        /// <summary>The same, with the copy's clash window and its perfect clash frames given (an ordinary enemy's slow attacks: <see cref="Runs.EnemyStrings"/>).</summary>
        public static Technique Apply(Technique t, IEnumerable<UpgradeEffect> effects, int clashWindow, int perfectClash)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            int damage = t.Damage, stamina = t.StaminaCost, qi = t.QiCost, reach = t.ReachCm, knockback = t.KnockbackCm;
            int lunge = t.LungeCm, advance = t.AdvanceCm, dash = t.DashCm, startup = t.StartupFrames, active = t.ActiveFrames;
            int heal = t.Heal, seal = t.SealFrames, invincible = t.InvincibleFrames, buffDamage = t.BuffDamagePct, buffFrames = t.BuffFrames;
            int recovery = t.RecoveryFrames, hitstun = t.HitstunFrames, chainWindow = t.ChainWindowFrames, hopFrom = t.HopFromFrame;
            int advanceFrames = t.AdvanceFramesOnSheet, slideFrames = t.RecoveryAdvanceFramesOnSheet;
            bool knockdown = t.Knockdown, evadeCancel = t.EvadeCancel;
            int chargeFrames = t.ChargeFrames, chargeAt = t.ChargeAtOnSheet;
            string next = t.Next, charge = t.Charge, forward = t.Forward, sideways = t.Sideways, back = t.Back;
            var level = t.Level.Copy();
            foreach (var e in effects)
            {
                int v = e.Value;
                bool on = v != 0;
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
                    // A charged hit's charge is part of its wind-up, so it shrinks with it (扫堂腿 Lv2 B).
                    case "startup_pct":
                        startup = Math.Max(1, Pct(startup, v));
                        if (chargeFrames > 0) chargeFrames = Math.Max(1, Math.Min(startup - 1, Pct(chargeFrames, v)));
                        if (chargeAt > 0) chargeAt = Math.Max(1, Math.Min(startup, Pct(chargeAt, v)));
                        break;
                    // The whole move played faster (通背拳 Lv2 B, Chan: 30% faster = 130): every phase, its step and its leap with it. What it
                    // does to them (hitstun) and the clash and chain windows stay as long.
                    case "speed_pct":
                        startup = Faster(startup, v);
                        active = Faster(active, v);
                        if (recovery > 0) recovery = Faster(recovery, v);
                        if (hopFrom > 0) hopFrom = Faster(hopFrom, v);
                        if (advanceFrames > 0) advanceFrames = Math.Min(startup, Faster(advanceFrames, v));
                        if (slideFrames > 0) slideFrames = Math.Min(recovery, Faster(slideFrames, v));
                        if (chargeFrames > 0) chargeFrames = Math.Min(startup - 1, Faster(chargeFrames, v));
                        if (chargeAt > 0) chargeAt = Math.Min(startup, Faster(chargeAt, v));
                        chainWindow = Math.Min(chainWindow, recovery);
                        break;
                    case "hitstun_pct": hitstun = Pct(hitstun, v); break;
                    case "active_pct": active = Math.Max(1, Pct(active, v)); break;
                    case "heal_pct": heal = Pct(heal, v); break;
                    case "seal_pct": seal = Pct(seal, v); break;
                    case "invincible_pct": invincible = Pct(invincible, v); break;
                    // Invincible all through the wind-up, until the hit comes out (Chan: "i-frame on startup until hit").
                    case "invincible_startup": if (on) invincible = Math.Max(invincible, startup); break;
                    case "knockdown": knockdown = on; break;
                    case "evade_cancel": evadeCancel = on; break;
                    case "buff_damage_add": buffDamage += v; break;
                    case "buff_frames_add": buffFrames += v; break;
                    case "armor": level.Armor = on; break;
                    case "light_armor": level.LightArmor = on; break;
                    case "ignore_grab": level.IgnoreGrabs = on; break;
                    case "unblockable": level.Unblockable = on; break;
                    case "damage_taken_pct": level.DamageTakenPct = Pct(level.DamageTakenPct, v); break;
                    case "empowered_reach_pct": level.EmpoweredReachPct = Pct(level.EmpoweredReachPct, v); break;
                    case "qi_gain_pct": level.QiGainPct = Pct(level.QiGainPct, v); break;
                    case "hit_qi": level.HitQi += v; break;
                    case "drain_stamina": level.DrainStamina += v; break;
                    case "drain_qi": level.DrainQi += v; break;
                    case "drain_hp": level.DrainHp += v; break;
                    case "down_damage_pct": level.DownDamagePct = Pct(level.DownDamagePct, v); break;
                    case "stagger_frames": level.StaggerFrames = Math.Max(level.StaggerFrames, v); break;
                    case "empowered_heal": level.EmpoweredHeal += v; break;
                    case "grab_refund": level.GrabRefund = on; break;
                    case "block_through_pct": level.BlockThroughPct = Pct(level.BlockThroughPct, v); break;
                    case "block_stamina_pct": level.BlockStaminaPct = Pct(level.BlockStaminaPct, v); break;
                    case "block_drain_stamina": level.BlockDrainStamina += v; break;
                    case "block_heal": level.BlockHeal += v; break;
                    case "block_qi": level.BlockQi += v; break;
                    case "block_damage": level.BlockDamage += v; break;
                    case "parry_stagger_add": level.ParryStaggerAdd += v; break;
                    case "just_dodge": level.JustDodges = on; break;
                    case "just_dodge_qi": level.JustDodgeQi = v; break;
                    case "just_dodge_stagger": level.JustDodgeStagger = Math.Max(level.JustDodgeStagger, v); break;
                    case "just_dodge_heal": level.JustDodgeHeal += v; break;
                    case "land_buff_frames": level.LandBuffFrames += v; break;
                    case "land_buff_pct": level.LandBuffPct = v; break;
                    case "attack_down": level.AttackDownFrames = Math.Max(level.AttackDownFrames, v); break;
                    case "defense_down": level.DefenseDownFrames = Math.Max(level.DefenseDownFrames, v); break;
                    case "no_grab": level.NoGrabFrames = Math.Max(level.NoGrabFrames, v); break;
                    case "seal_neigong": level.SealNeigongFrames = Math.Max(level.SealNeigongFrames, v); break;
                    case "petrify": level.Petrify = on; break;
                    case "blind": level.BlindFrames = Math.Max(level.BlindFrames, v); break;
                    case "heal_cleanse": level.HealCleanse = on; break;
                    case "heal_armor": level.HealArmorFrames = Math.Max(level.HealArmorFrames, v); break;
                    case "heal_haste": level.HealHasteFrames = Math.Max(level.HealHasteFrames, v); break;
                    case "buff_stamina_pct": level.BuffStaminaPct += v; break;
                    case "exhausted_use": level.UsableExhausted = on; break;
                    case "dash_twice": level.DashTwice = on; break;
                    case "double_jump": level.DoubleJump = on; break;
                    case "dive_kick": level.DiveKick = on; break;
                    case "guard_walk": level.GuardWalk = on; break;
                    case "guard_parry": level.GuardParry = on; break;
                    case "channel_cancel": level.ChannelCancel = on; break;
                    case "buff_wave": level.BuffWave = on; break;
                    case "stun_pct": level.StunPct = Pct(level.StunPct, v); break;
                    case "charge_at": chargeAt = v; break;
                    case "next": next = e.Link; break;
                    case "charge": charge = e.Link; break;
                    case "forward": forward = e.Link; break;
                    case "sideways": sideways = e.Link; break;
                    case "back": back = e.Link; break;
                    case "stance_qi_frames": level.StanceQiFrames = v; break;
                    case "stance_heal_frames": level.StanceHealFrames = v; break;
                    default: throw new ArgumentException($"'{e.Key}' is not a skill effect", nameof(effects));
                }
            }

            // The same limits techniques.csv puts on a row, for the numbers a level can change, and effects only where they can work.
            void Fail(string why) => throw new ArgumentException($"{t.Id} upgraded: {why}", nameof(effects));
            if (clashWindow > startup) Fail($"'clash_window' ({clashWindow}) longer than 'startup' ({startup})");
            if (t.EarlyBlockFrames + t.PerfectParryFrames > active)
                Fail($"'early_block' + 'perfect_parry' ({t.EarlyBlockFrames} + {t.PerfectParryFrames}) longer than 'active' ({active})");
            if (t.HitRecoveryFrames > 0 && t.HitRecoveryFrames >= active + t.RecoveryFrames)
                Fail($"'hit_recovery' ({t.HitRecoveryFrames}) not shorter than 'active' + 'recovery' ({active + t.RecoveryFrames})");
            if (invincible > startup + active + recovery) Fail($"'invincible' ({invincible}) longer than the whole move");
            if (knockback > TechniqueCsv.MaxKnockback) Fail($"'knockback' ({knockback}) over {TechniqueCsv.MaxKnockback} cm");
            if (advance > TechniqueCsv.MaxAdvance) Fail($"'advance' ({advance}) over {TechniqueCsv.MaxAdvance} cm");
            if (dash > TechniqueCsv.MaxDash || lunge > TechniqueCsv.MaxDash) Fail($"'dash' or 'lunge' over {TechniqueCsv.MaxDash} cm");
            if (seal > TechniqueCsv.MaxSeal) Fail($"'seal' ({seal}) over {TechniqueCsv.MaxSeal} frames");
            if (heal > TechniqueCsv.MaxHeal) Fail($"'heal' ({heal}) over {TechniqueCsv.MaxHeal} HP");
            if (knockdown && t.ReachCm == 0) Fail("'knockdown' on a move that never hits");
            if (evadeCancel && t.RecoveryFrames == 0) Fail("'evade_cancel' on a move with no recovery");
            bool hits = t.ReachCm > 0;
            if (!hits && (level.Unblockable || level.QiGainPct != 100 || level.HitQi > 0 || level.DrainStamina > 0 || level.DrainQi > 0
                    || level.DrainHp > 0 || level.StaggerFrames > 0 || level.EmpoweredHeal > 0 || level.DownDamagePct != 100))
                Fail("a hit effect on a move that never hits");
            if (t.IsGrab && (level.Unblockable || level.StaggerFrames > 0)) Fail("'unblockable' or 'stagger_frames' on a grab (grabs go through blocks already)");
            if (level.GrabRefund && !t.IsGrab) Fail("'grab_refund' on a move that isn't a grab");
            if (level.DownDamagePct != 100 && !t.HitsDown) Fail("'down_damage_pct' on a move that can't hit a fighter lying down (not 下路)");
            if ((level.EmpoweredHeal > 0 || level.EmpoweredReachPct != 100) && !t.CanEmpower && !t.AlwaysEmpowered)
                Fail("an 'empowered_' effect on a move with no empowered version (empower_qi 0)");
            bool blocks = t.IsGuard || t.PerfectParryFrames > 0;
            if (!blocks && (level.BlockThroughPct != 100 || level.BlockDrainStamina > 0 || level.BlockHeal > 0 || level.BlockQi > 0
                    || level.BlockDamage > 0 || level.ParryStaggerAdd > 0))
                Fail("a block effect on a move that doesn't block");
            if (level.BlockStaminaPct != 100 && !t.IsGuard) Fail("'block_stamina_pct' on a move that isn't a 硬气功 guard");
            if (level.ParryStaggerAdd > 0 && t.PerfectParryFrames == 0) Fail("'parry_stagger_add' on a move with no perfect parry");
            if ((level.JustDodges || level.JustDodgeQi > 0 || level.JustDodgeStagger > 0 || level.JustDodgeHeal > 0) && invincible == 0)
                Fail("a just dodge effect on a move with no invincible frames");
            if (level.LandBuffFrames > 0 && !t.IsJump) Fail("'land_buff_frames' on a move that isn't a jump");
            if (!hits && level.Debuffs) Fail("a debuff on a move that never hits");
            int longest = Math.Max(Math.Max(level.AttackDownFrames, level.DefenseDownFrames), Math.Max(level.NoGrabFrames, level.SealNeigongFrames));
            longest = Math.Max(longest, level.BlindFrames);
            longest = Math.Max(longest, Math.Max(level.HealArmorFrames, level.HealHasteFrames));
            if (longest > TechniqueCsv.MaxSeal) Fail($"a debuff or buff over {TechniqueCsv.MaxSeal} frames");
            if (level.Petrify && t.CrippleFrames == 0) Fail("'petrify' on a move with no movement lock (cripple)");
            if ((level.HealCleanse || level.HealArmorFrames > 0 || level.HealHasteFrames > 0) && !t.IsHeal)
                Fail("a 'heal_' effect on a move that doesn't heal");
            if (level.BuffStaminaPct > 0 && !t.IsBuff) Fail("'buff_stamina_pct' on a move that isn't a 易筋经 buff");
            if (level.BuffStaminaPct > 100) Fail($"'buff_stamina_pct' ({level.BuffStaminaPct}) over 100");
            if (level.DashTwice && !(t.IsDash && !t.IsJump)) Fail("'dash_twice' on a move that isn't a 轻功 dash");
            if (level.DoubleJump && t.DoubleJump.Length == 0) Fail("'double_jump' on a move with no 'double_jump' in techniques.csv");
            if (level.DiveKick && t.DiveKick.Length == 0) Fail("'dive_kick' on a move with no 'dive_kick' in techniques.csv");
            if ((level.GuardWalk || level.GuardParry) && !t.IsGuard) Fail("a 'guard_' effect on a move that isn't a 硬气功 guard");
            if (level.ChannelCancel && t.Category != Category.Lianqi) Fail("'channel_cancel' on a move that isn't 炼气");
            if (level.BuffWave && !t.IsBuff) Fail("'buff_wave' on a move that isn't a 易筋经 buff");
            if (level.StunPct != 100 && !hits) Fail("'stun_pct' on a move that never hits");
            if (charge.Length > 0 && (!hits || t.IsGrab)) Fail("a 'charge' on a move that isn't a strike");
            if (charge.Length > 0 && chargeFrames > 0) Fail("a 'charge' on a charged hit (it can't be charged again)");
            if (charge == t.Id || next == t.Id || forward == t.Id || sideways == t.Id || back == t.Id) Fail("a link to the hit itself");
            if (chargeAt != 0 && charge.Length == 0) Fail("'charge_at' on a hit with no charge");
            if (chargeAt < 0 || chargeAt > startup) Fail($"'charge_at' ({chargeAt}) not a frame of the wind-up (1 to {startup})");
            // (A ready stance has stick variants too: 鹤形拳 Lv1's other two stances, Chan 2026-12-24.)
            if ((forward.Length > 0 || sideways.Length > 0 || back.Length > 0) && !hits && !t.Ready)
                Fail("a 'forward', 'sideways' or 'back' hit on a move that never hits");
            if ((level.StanceQiFrames > 0 || level.StanceHealFrames > 0) && !t.Ready) Fail("a 'stance_' effect on a move that isn't a ready stance");
            if (next.Length > 0 && t.ChainWindowFrames == 0) Fail($"a 'next' hit ({next}) on a hit with no chain_window to press it in");

            var copy = new Technique(
                t.Id, t.Name, t.Category, t.Weight, t.IsWeapon,
                startup, active, recovery, clashWindow, perfectClash,
                stamina, qi, damage, t.Clashable,
                hitstunFrames: hitstun,
                reachCm: reach,
                next: next,
                chainWindowFrames: chainWindow,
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
                hitsDown: t.HitsDownOnSheet,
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
                advanceFrames: advanceFrames,
                recoveryAdvanceFrames: slideFrames,
                evadeCancel: evadeCancel,
                holdDistanceCm: t.HoldDistanceCm,
                breakFrames: t.BreakFrames,
                holdDragCm: t.HoldDragCm,
                dragFrom: t.DragFrom,
                dodgeWindowPct: t.DodgeWindowPct,
                doubleJump: t.DoubleJump,
                diveKick: t.DiveKick,
                air: t.Air,
                chainNumber: t.ChainNumber,
                dodgeCancel: t.DodgeCancel,
                heights: t.Heights,
                dizzy: t.Dizzy,
                sweep: t.Sweep,
                charge: charge,
                chargeFrames: chargeFrames,
                chargeAt: chargeAt,
                chainAt: t.ChainAt,
                headLock: t.HeadLock,
                gripHand: t.GripHand,
                grippedArm: t.GrippedArm,
                handoverHand: t.HandoverHand,
                handoverFromPct: t.HandoverFromPct,
                handoverToPct: t.HandoverToPct,
                dashFrom: t.DashFromFrame,
                stun: t.StunOnSheet,
                upgradeOf: t.UpgradeOf,
                forward: forward,
                sideways: sideways,
                circleCm: t.CircleCm,
                loseLockFrames: t.LoseLockFrames,
                circleInCm: t.CircleInCm,
                ready: t.Ready,
                hopCm: t.HopCm,
                hopFrom: hopFrom,
                mixOf: t.MixOf,
                qiGainPct: t.QiGainPct,
                dodgeCancelFrom: t.DodgeCancelFromPct,
                back: back,
                strikeGuardAngle: t.StrikeGuardAngle,
                fallForward: t.FallForward,
                enemyOnly: t.EnemyOnly,
                blockTouch: t.BlockTouch,
                nextStartupPct: t.NextStartupPct);
            copy.Level = level;
            return copy;
        }

        private static int Faster(int frames, int speedPct) => Math.Max(1, (frames * 100 + speedPct / 2) / Math.Max(1, speedPct));

        private static int Pct(int value, int pct) => (value * pct + 50) / 100;
    }
}
