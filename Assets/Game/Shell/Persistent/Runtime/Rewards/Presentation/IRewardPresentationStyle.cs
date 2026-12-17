using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// One way to show a reward arriving: fly, open a chest, a big-win burst… Register more styles with
    /// <c>services.AddSingletonToCollection&lt;IRewardPresentationStyle&gt;(…)</c> and pick them by <see cref="Id"/>.
    /// </summary>
    public interface IRewardPresentationStyle
    {
        /// <summary>Lowercase id requests and the config name, such as <c>fly</c>.</summary>
        string Id { get; }

        /// <summary>
        /// Animates <see cref="RewardPresentationContext.Item"/> into its target and reports each part that lands
        /// through <see cref="RewardPresentationContext.Receive"/>. The service delivers what is left when it ends.
        /// </summary>
        UniTask PlayAsync(RewardPresentationContext context, CancellationToken cancellationToken);
    }

    /// <summary>One item on its way to one target.</summary>
    public sealed class RewardPresentationContext
    {
        private readonly IRewardTarget _target;
        private long _received;

        public RewardPresentationContext(RewardItem item, IRewardTarget target, RectTransform origin, Sprite icon,
            RewardFlyOverride fly = null)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            Origin = origin;
            Icon = icon;
            Fly = fly;
        }

        public RewardItem Item { get; }

        /// <summary>Where the item starts; null when it starts at the target, such as a reward earned elsewhere.</summary>
        public RectTransform Origin { get; }

        /// <summary>Where the item lands.</summary>
        public RectTransform Destination => _target.Anchor;

        /// <summary>The kind's icon: a currency's from the Rewards config, another kind's from its handler.</summary>
        public Sprite Icon { get; }

        /// <summary>The request's fly look; a style applies it over the kind's and the default.</summary>
        public RewardFlyOverride Fly { get; }

        /// <summary>The part of the item that has not landed yet.</summary>
        public long Remaining => Item.Amount - _received;

        /// <summary>Lands part of the item: the target counts it up. Never lands more than the item.</summary>
        public void Receive(long amount)
        {
            long landed = Math.Min(Math.Max(0, amount), Remaining);
            if (landed <= 0)
            {
                return;
            }

            _received += landed;
            _target.Receive(landed);
        }
    }
}
