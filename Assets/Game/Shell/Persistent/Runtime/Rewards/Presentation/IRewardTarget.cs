using System;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Where rewards of one kind land, such as a coin counter. It shows the real balance minus what it holds, so
    /// its number counts up as the presentation lands parts instead of jumping before the reward arrives.
    /// </summary>
    public interface IRewardTarget
    {
        /// <summary>The reward kind it shows, such as <c>coin</c>.</summary>
        string Kind { get; }

        /// <summary>The point rewards fly to, such as the counter's icon; null while it is not on screen.</summary>
        RectTransform Anchor { get; }

        /// <summary>Holds back an amount that is on its way.</summary>
        void Hold(long amount);

        /// <summary>Releases part of the held amount as it lands.</summary>
        void Receive(long amount);
    }

    /// <summary>The targets on screen. A target registers when it shows and disposes the lease when it hides.</summary>
    public interface IRewardTargetRegistry
    {
        IDisposable Register(IRewardTarget target);
    }
}
