namespace Shaolin36.Core.Data
{
    /// <summary>
    /// What skill levels (upgrades.csv) add to a hit beyond its sheet numbers: hit, block, parry, dodge and grab effects. Only
    /// <see cref="TechniqueUpgrades.Apply"/> sets them, on a fighter's upgraded copy of the hit; every hit from techniques.csv
    /// has <see cref="None"/>, which changes nothing.
    /// </summary>
    public sealed class LevelEffects
    {
        /// <summary>No level effects: what every hit on the sheet has.</summary>
        public static readonly LevelEffects None = new LevelEffects();

        // ---- the move itself

        /// <summary>Hyper armor in its startup and active frames: hits deal damage but don't interrupt it (罗汉拳 Lv1 A, 狮吼功 Lv2 A, 易筋经 Lv2 A).</summary>
        public bool Armor { get; internal set; }

        /// <summary>From its first frame to its last, light hits deal damage but don't interrupt it; heavier ones and energy do (通背拳 Lv3 A).</summary>
        public bool LightArmor { get; internal set; }

        /// <summary>From its first frame to its last, a grab can't catch this fighter (通背拳 Lv3 B).</summary>
        public bool IgnoreGrabs { get; internal set; }

        /// <summary>
        /// Goes through a 硬气功 guard and a 少林柔掌 plain block; only a perfect parry still deflects it (Chan). Clashes still
        /// happen (罗汉拳 Lv1 B, 打穴冲指 Lv2 B, 狮吼功 Lv3 A).
        /// </summary>
        public bool Unblockable { get; internal set; }

        /// <summary>While doing this move, the fighter takes this % of a hit's damage (100 = all; 铁砂掌 Lv2 A).</summary>
        public int DamageTakenPct { get; internal set; } = 100;

        /// <summary>Empowered (its empower_qi spent), the reach is this % (100 = unchanged; 铁砂掌 Lv3 B).</summary>
        public int EmpoweredReachPct { get; internal set; } = 100;

        // ---- when it lands (a grab: when it catches, for the drains)

        /// <summary>Qi the striker gains when it lands: this % of rules qi_per_hit (罗汉拳 Lv2 B).</summary>
        public int QiGainPct { get; internal set; } = 100;

        /// <summary>Stun a landed hit takes from an enemy's gauge: this % of its own (罗汉拳 Lv2 B: 2nd and 3rd hits double).</summary>
        public int StunPct { get; internal set; } = 100;

        /// <summary>Qi the striker gains when it lands, on top (小擒拿手 Lv3 B).</summary>
        public int HitQi { get; internal set; }

        /// <summary>Stamina the defender loses when it lands (a grab: when it catches, even if they break out; 虎形拳, 铁砂掌, 擒拿).</summary>
        public int DrainStamina { get; internal set; }

        /// <summary>Qi the defender loses when it lands (a grab: when it catches; 虎形拳 Lv2 B, 铁砂掌 Lv1 B).</summary>
        public int DrainQi { get; internal set; }

        /// <summary>HP taken from the defender on top of the damage, and given to the striker (无相劫指 Lv3 A).</summary>
        public int DrainHp { get; internal set; }

        /// <summary>The hit's damage, in %, on a fighter lying knocked down (扫堂腿 Lv1 B: 200, double). 100 = unchanged.</summary>
        public int DownDamagePct { get; internal set; } = 100;

        /// <summary>
        /// Landed (not blocked), the defender is staggered for at least this many frames instead of hitstun: no 轻功 escape
        /// out of it (虎形拳 Lv3 A).
        /// </summary>
        public int StaggerFrames { get; internal set; }

        /// <summary>Landed while empowered, the striker heals this much (铁砂掌 Lv3 A).</summary>
        public int EmpoweredHeal { get; internal set; }

        /// <summary>A grab that holds to the end (all strikes, or the throw) gives its stamina back (龙爪手 Lv2 B).</summary>
        public bool GrabRefund { get; internal set; }

        // ---- blocking and parrying with it

        /// <summary>
        /// Of what rules block_heavy_damage_pct lets through a block of a heavy or energy strike, this % still gets through
        /// (100 = unchanged; 少林柔掌 and 硬气功 Lv1 B).
        /// </summary>
        public int BlockThroughPct { get; internal set; } = 100;

        /// <summary>Each 硬气功 block costs this % of the rules' block_stamina_* (硬气功 Lv1 A).</summary>
        public int BlockStaminaPct { get; internal set; } = 100;

        /// <summary>Each block or parry with it costs the striker this much stamina (少林柔掌 Lv2 A).</summary>
        public int BlockDrainStamina { get; internal set; }

        /// <summary>Each block or parry with it heals the defender this much (少林柔掌 Lv3 A).</summary>
        public int BlockHeal { get; internal set; }

        /// <summary>Each block or parry with it gives the defender this much Qi (硬气功 Lv2 A).</summary>
        public int BlockQi { get; internal set; }

        /// <summary>Each block or parry with it deals this much damage back to the striker (少林柔掌 Lv3 B, 硬气功 Lv3 A).</summary>
        public int BlockDamage { get; internal set; }

        /// <summary>A perfect parry with it staggers the striker this many frames longer (少林柔掌 Lv2 B).</summary>
        public int ParryStaggerAdd { get; internal set; }

        // ---- dodging with it

        /// <summary>A 纵云梯 jump whose i-frames slip a strike is a just dodge too (纵云梯 Lv2 B). A dash always is.</summary>
        public bool JustDodges { get; internal set; }

        /// <summary>A just dodge with it gives this much Qi instead of rules just_dodge_qi (0 = the rules' amount; 瞬身术 Lv2 B).</summary>
        public int JustDodgeQi { get; internal set; }

        /// <summary>A just dodge with it staggers the striker this many frames (瞬身术 Lv3 A).</summary>
        public int JustDodgeStagger { get; internal set; }

        /// <summary>A just dodge with it heals this much (瞬身术 Lv3 B).</summary>
        public int JustDodgeHeal { get; internal set; }

        // ---- landing a jump

        /// <summary>Landing the jump gives a 易筋经-style attack buff this many frames long (纵云梯 Lv2 A).</summary>
        public int LandBuffFrames { get; internal set; }

        /// <summary>That buff's damage % (150 = +50%).</summary>
        public int LandBuffPct { get; internal set; } = 100;

        // ---- debuffs a landed hit puts on the defender (a grab: its throw, or a multi-strike grab's last strike)

        /// <summary>Attack down for this many frames: the defender's hits deal rules attack_down_pct (狮吼功 Lv1 A, 龙爪手 Lv3 A).</summary>
        public int AttackDownFrames { get; internal set; }

        /// <summary>Defense down for this many frames: the defender takes rules defense_down_pct (狮吼功 Lv1 B).</summary>
        public int DefenseDownFrames { get; internal set; }

        /// <summary>No grabs (擒拿) for this many frames (小擒拿手 Lv3 A).</summary>
        public int NoGrabFrames { get; internal set; }

        /// <summary>内功 sealed for this many frames, on top of the move's 外功 seal (打穴冲指 Lv3 B).</summary>
        public int SealNeigongFrames { get; internal set; }

        /// <summary>Blinded for this many frames: the defender loses the lock-on (鹤形拳 Lv4 A's eye jab; <see cref="Fighters.Fighter.Blind"/>).</summary>
        public int BlindFrames { get; internal set; }

        /// <summary>
        /// The move's movement lock (<see cref="Technique.CrippleFrames"/>) petrifies instead: no walking at all, no quick step, no
        /// 轻功, for as long; attacks still work and it still turns to face you (无相劫指 Lv3 B).
        /// </summary>
        public bool Petrify { get; internal set; }

        // ---- when a 炼气 channel finishes (佛心法's heal, 易筋经's buff)

        /// <summary>A finished heal clears the healer's debuffs (佛心法 Lv2 B).</summary>
        public bool HealCleanse { get; internal set; }

        /// <summary>A finished heal gives hyper armor for this many frames (佛心法 Lv3 A).</summary>
        public int HealArmorFrames { get; internal set; }

        /// <summary>A finished heal gives this many frames of fast walking at rules haste_walk_pct (佛心法 Lv3 B).</summary>
        public int HealHasteFrames { get; internal set; }

        /// <summary>A finished 易筋经 buff gives back this % of max stamina (易筋经 Lv3 A).</summary>
        public int BuffStaminaPct { get; internal set; }

        /// <summary>Can be started while exhausted (易筋经 Lv3 B).</summary>
        public bool UsableExhausted { get; internal set; }

        // ---- holding a ready stance (鹤形拳 Lv3, Chan 2026-12-24), with an enemy about

        /// <summary>Held in the stance, one Qi icon comes back every this many frames, a tenth at a time (鹤形拳 Lv3 A). 0 = none.</summary>
        public int StanceQiFrames { get; internal set; }

        /// <summary>Held in the stance, 1 HP comes back every this many frames (鹤形拳 Lv3 B). 0 = none.</summary>
        public int StanceHealFrames { get; internal set; }

        // ---- new actions

        /// <summary>A 瞬身术 dash can go again once, pressed in its recovery (or buffered from its flight): 瞬身术 Lv2 A.</summary>
        public bool DashTwice { get; internal set; }

        /// <summary>A fresh tap of the jump's button in the air starts its double jump (<see cref="Technique.DoubleJump"/>): 纵云梯 Lv3 A.</summary>
        public bool DoubleJump { get; internal set; }

        /// <summary>A fresh tap of the jump's button in the air starts its dive kick (<see cref="Technique.DiveKick"/>): 纵云梯 Lv3 B.</summary>
        public bool DiveKick { get; internal set; }

        /// <summary>The 硬气功 guard can walk while held (rules guard_walk_pct): 硬气功 Lv2 B.</summary>
        public bool GuardWalk { get; internal set; }

        /// <summary>A strike that meets the 硬气功 guard in its first rules guard_parry_frames is a perfect parry: 硬气功 Lv3 B.</summary>
        public bool GuardParry { get; internal set; }

        /// <summary>A quick step or a 轻功 move can cut the whole 炼气 move short, its channel too (佛心法 Lv2 A).</summary>
        public bool ChannelCancel { get; internal set; }

        /// <summary>A finished 易筋经 buff sends out an energy wave (rules wave_*): close by, it staggers, no damage (易筋经 Lv2 B).</summary>
        public bool BuffWave { get; internal set; }

        /// <summary>True if a landed hit with it puts any of the debuffs above on the defender (the seal and lock aside).</summary>
        public bool Debuffs => AttackDownFrames > 0 || DefenseDownFrames > 0 || NoGrabFrames > 0 || SealNeigongFrames > 0 || BlindFrames > 0;

        internal LevelEffects Copy() => (LevelEffects)MemberwiseClone();
    }
}
