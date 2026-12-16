using System.Collections.Generic;
using System.Linq;
using Game.Persistent;
using Game.Tracking;
using UnityArchitect.Systems.Analytics;

namespace Game.Rewards
{
    /// <summary>
    /// Reports the balance of each reward kind that is not a currency, such as a booster, as the
    /// <c>balance_&lt;name&gt;_n</c> user property. Only kinds the <see cref="TrackingConfig"/> names are reported,
    /// read from handlers that are both an <see cref="IRewardKindSource"/> and an <see cref="IRewardBalanceSource"/>.
    /// Nothing is reported before the player's progress opens. Main thread only.
    /// </summary>
    internal sealed class RewardBalanceUserPropertySource : ITrackingUserPropertySource
    {
        private readonly GamePlayerProgressService _progress;
        private readonly IReadOnlyList<IRewardHandler> _handlers;
        private readonly TrackingConfig _config;

        public RewardBalanceUserPropertySource(GamePlayerProgressService progress,
            IEnumerable<IRewardHandler> handlers, TrackingConfig config)
        {
            _progress = progress;
            _handlers = (handlers ?? Enumerable.Empty<IRewardHandler>()).ToList();
            _config = config;
        }

        public void Collect(IDictionary<string, AnalyticsValue> properties)
        {
            if (_config == null || _progress == null || !_progress.IsOpen)
            {
                return;
            }

            foreach (IRewardHandler handler in _handlers)
            {
                if (!(handler is IRewardKindSource kinds) || !(handler is IRewardBalanceSource balances))
                {
                    continue;
                }

                foreach (string kind in kinds.Kinds)
                {
                    string name = _config.ResourceNameOf(kind);
                    if (!string.IsNullOrEmpty(name))
                    {
                        properties["balance_" + name + "_n"] =
                            AnalyticsValue.FromInteger(balances.BalanceOf(_progress.Session, kind));
                    }
                }
            }
        }
    }
}
