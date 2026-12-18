namespace Shaolin36.Core.Fighters
{
    /// <summary>What a fighter is doing on this tick.</summary>
    public enum FighterState
    {
        /// <summary>Free to act: a slot press starts its technique this tick.</summary>
        Idle,
        /// <summary>Winding up a technique; the clash window is the end of this phase.</summary>
        Startup,
        /// <summary>The technique's hit (or parry window) is live.</summary>
        Active,
        /// <summary>Finishing a technique; can't act until it ends.</summary>
        Recovery,
        /// <summary>Frozen after being hit.</summary>
        Hitstun,
        /// <summary>Broken out of a move by a lost clash or a perfect parry; open to punishment.</summary>
        Stagger,
        /// <summary>Knocked back by a same-weight clash or a won perfect clash, or recovering from a successful parry.</summary>
        Recoil,
        /// <summary>Doing a quick step (the short slide, then its few recovery frames). Can be hit like any other time.</summary>
        QuickStep,
        /// <summary>Caught by a 擒拿 grab: held until the throw lands, unable to act, escape or be grabbed again.</summary>
        Grabbed,
        /// <summary>
        /// Knocked down on the floor (a 擒拿 throw). Only moves with hits_down can hit them (none yet). After down_min frames,
        /// any slot button rises and a direction rolls away; not while exhausted.
        /// </summary>
        KnockedDown,
        /// <summary>Getting up from a knockdown (quick rise): invincible, then free.</summary>
        Rising,
        /// <summary>Rolling away from a knockdown: invincible, slides roll_distance, then free.</summary>
        Rolling,
        /// <summary>
        /// Chan's dizzy, the head shaking. Two ways in: a 狮吼功 hit on you with no poise left (the rules' dizzy_frames; the first hit
        /// ends it, into that hit's own reaction), or an enemy's stun gauge emptied (stun_dizzy_frames, <see cref="Fighter.IsStunDizzy"/>:
        /// hits react as usual and it comes back to this once they're over, until the time runs out). Can't act, escape (no 轻功
        /// or parry out of it) or regain stamina.
        /// </summary>
        Dizzy,
        /// <summary>
        /// Chan's kneel: a wall collision exhausted the fighter on their feet, so they drop to one knee for the rules' kneel_frames.
        /// Can't act or escape (no 轻功 or parry out of it); stamina refills as usual. The first hit ends it, into that hit's own reaction.
        /// </summary>
        Kneel,
    }

    public static class FighterStates
    {
        /// <summary>True for the three states where the fighter is performing a technique.</summary>
        public static bool IsInMove(this FighterState s) =>
            s == FighterState.Startup || s == FighterState.Active || s == FighterState.Recovery;

        /// <summary>True for the states where something was done to the fighter and they wait it out.</summary>
        /// <summary>True while on the floor or getting up from it.</summary>
        public static bool IsGroundState(this FighterState s) =>
            s == FighterState.KnockedDown || s == FighterState.Rising || s == FighterState.Rolling;

        public static bool IsStunned(this FighterState s) =>
            s == FighterState.Hitstun || s == FighterState.Stagger || s == FighterState.Recoil || s == FighterState.Grabbed
            || s == FighterState.Dizzy || s == FighterState.Kneel;
    }
}
