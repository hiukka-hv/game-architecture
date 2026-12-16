using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>Optional for a reward handler: the icon of each kind it stores, such as a booster's.</summary>
    public interface IRewardIconSource
    {
        /// <summary>The kind's icon, or null when this source does not know the kind.</summary>
        Sprite IconOf(string kind);
    }

    /// <summary>
    /// The icon of any reward kind: a currency's from the Rewards config, another kind's from the handler that
    /// stores it. Screens such as the Shop use it to draw rewards. Immutable after construction.
    /// </summary>
    public sealed class RewardIcons
    {
        private readonly RewardsConfig _config;
        private readonly IEnumerable<IRewardHandler> _handlers;

        public RewardIcons(RewardsConfig config, IEnumerable<IRewardHandler> handlers)
        {
            _config = config;
            _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
        }

        /// <summary>The reward's own icon when it has one, otherwise its kind's.</summary>
        public Sprite IconOf(RewardEntry reward)
        {
            if (reward == null)
            {
                throw new ArgumentNullException(nameof(reward));
            }

            return reward.Icon != null ? reward.Icon : IconOf(reward.Kind);
        }

        /// <summary>The kind's icon, or null when no config or handler has one.</summary>
        public Sprite IconOf(string kind)
        {
            Sprite icon = _config != null ? _config.IconOf(kind) : null;
            return icon != null
                ? icon
                : _handlers.OfType<IRewardIconSource>().Select(source => source.IconOf(kind))
                    .FirstOrDefault(found => found != null);
        }
    }
}
