using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Marks a string field that holds a reward kind; the Inspector offers the Rewards config's currencies and the
    /// kinds every config asset that is an <see cref="IRewardKindSource"/> lists, such as a game's booster config.
    /// </summary>
    public sealed class RewardKindAttribute : PropertyAttribute
    {
    }
}
