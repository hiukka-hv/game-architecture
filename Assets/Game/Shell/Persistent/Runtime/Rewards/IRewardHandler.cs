using System.Collections.Generic;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>
    /// Stores one family of reward kinds. A feature registers its handler with
    /// <c>services.AddSingletonToCollection&lt;IRewardHandler&gt;</c>; the reward service finds the handler for each
    /// item. Apply writes into the draft only: the service commits the whole grant at once, so a grant is stored
    /// whole or not at all.
    /// </summary>
    public interface IRewardHandler
    {
        bool CanHandle(string kind);

        void Apply(PlayerProgressDraft draft, RewardItem item);
    }

    /// <summary>
    /// Optional for a handler: lists the kinds it stores, so tools such as the Debug popup can offer them by name.
    /// </summary>
    public interface IRewardKindSource
    {
        IEnumerable<string> Kinds { get; }
    }
}
