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

    /// <summary>
    /// Optional for a handler that is also an <see cref="IRewardKindSource"/>: how much of each kind the player
    /// holds, so tracking can report it as the <c>balance_&lt;name&gt;_n</c> user property. Read on the main thread.
    /// </summary>
    public interface IRewardBalanceSource
    {
        long BalanceOf(PlayerProgressSession progress, string kind);
    }
}
