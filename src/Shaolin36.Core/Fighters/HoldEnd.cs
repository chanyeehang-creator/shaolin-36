namespace Shaolin36.Core.Fighters
{
    /// <summary>How a 擒拿 grab's hold ended (<see cref="Fighter.AfterHold"/>).</summary>
    public enum HoldEnd
    {
        /// <summary>Still holding, or no hold this move.</summary>
        None,

        /// <summary>The hold ran out and the throw landed (小擒拿手: the kick).</summary>
        Thrown,

        /// <summary>A multi-strike grab's last strike (龙爪手's third).</summary>
        LastStrike,

        /// <summary>A multi-strike grab with no tap in time: the held fighter slipped free.</summary>
        LetGo,
    }
}
