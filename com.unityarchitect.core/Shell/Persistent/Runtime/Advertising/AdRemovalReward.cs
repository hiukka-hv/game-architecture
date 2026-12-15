using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    /// <summary>Whether a pack removed ads, saved with the player's progress.</summary>
    [Serializable]
    public sealed class AdRemovalData
    {
        public bool Removed;
    }

    /// <summary>
    /// The reward kind <c>remove_ads</c>: a pack that grants it removes the formats listed on
    /// <see cref="AdRemovalPolicyFactory"/>, for good. Registered only when the game uses that policy.
    /// </summary>
    public static class AdRemovalReward
    {
        public const string Kind = "remove_ads";

        public static readonly PlayerProgressDataDefinition<AdRemovalData> Progress =
            new PlayerProgressDataDefinition<AdRemovalData>("ads.removal", 1, () => new AdRemovalData(),
                data => null, isRequired: false);

        /// <summary>True when the saved progress holds a remove-ads reward; false for a save without it.</summary>
        public static bool IsRemoved(PlayerProgressSession session)
        {
            try
            {
                return session.Read(Progress).Removed;
            }
            catch (KeyNotFoundException)
            {
                return false;
            }
        }
    }

    /// <summary>Stores the <c>remove_ads</c> reward kind in the player's progress.</summary>
    internal sealed class AdRemovalRewardHandler :
        IRewardHandler, IRewardKindSource, IPlayerProgressDefinitionContributor
    {
        public IEnumerable<string> Kinds => new[] { AdRemovalReward.Kind };

        public bool CanHandle(string kind) => kind == AdRemovalReward.Kind;

        public void Apply(PlayerProgressDraft draft, RewardItem item) =>
            draft.Set(AdRemovalReward.Progress, new AdRemovalData { Removed = true });

        public void RegisterDefinitions(GamePlayerProgressCatalog catalog) =>
            catalog.Register(AdRemovalReward.Progress, editable: false);
    }

    /// <summary>
    /// Applies a saved remove-ads reward to <see cref="AdRemoval"/> whenever the progress opens or changes, so a pack
    /// bought now or on an earlier launch keeps ads off. Main thread, for the lifetime of the persistent scene.
    /// </summary>
    internal sealed class AdRemovalProgressSync : ISceneServiceLifetime
    {
        private readonly AdRemoval _removal;
        private readonly GamePlayerProgressService _progress;
        private readonly IReadOnlyList<string> _removedByPurchase;

        public AdRemovalProgressSync(AdRemoval removal, GamePlayerProgressService progress,
            IReadOnlyList<string> removedByPurchase)
        {
            _removal = removal ?? throw new ArgumentNullException(nameof(removal));
            _progress = progress;
            _removedByPurchase = removedByPurchase ?? throw new ArgumentNullException(nameof(removedByPurchase));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_progress != null)
            {
                _progress.Changed += Apply;
                Apply();
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_progress != null)
            {
                _progress.Changed -= Apply;
            }

            return UniTask.CompletedTask;
        }

        // Only adds: the remove-ads entitlement may have removed the same formats, and a reward is never taken back.
        private void Apply()
        {
            if (_progress.IsOpen && AdRemovalReward.IsRemoved(_progress.Session))
            {
                _removal.SetPurchased(_removedByPurchase);
            }
        }
    }
}
