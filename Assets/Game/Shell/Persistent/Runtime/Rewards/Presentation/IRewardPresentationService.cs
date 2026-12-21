using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Shows rewards the player already received arriving where they belong, such as coins flying into the coin
    /// counter. Every screen that pays (win popup, shop, daily, missions) calls this; the style decides the look.
    /// </summary>
    public interface IRewardPresentationService
    {
        /// <summary>
        /// Plays the request's style for each item that has a visible <see cref="IRewardTarget"/>; an item without
        /// one waits in memory and plays when a target of its kind appears. Completes when the visible items arrived;
        /// cancelling stops the animation but the targets still end on the real balance.
        /// </summary>
        UniTask PresentAsync(RewardPresentationRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Holds items already granted back from every target of their kind until they are presented, so a counter
        /// that shows up first (such as one on the win popup) keeps the old number. Present it with
        /// <see cref="RewardPresentationRequest(RewardReservation, RectTransform, string)"/>; disposing it unpresented
        /// shows the real balance at once.
        /// </summary>
        RewardReservation Reserve(IEnumerable<RewardItem> items);

        /// <summary>
        /// As <see cref="Reserve"/>, for items about to be granted: the counters stand still from now until the items
        /// are presented. Dispose it when the grant does not happen, such as a cancelled purchase.
        /// </summary>
        RewardReservation ReserveUpcoming(IEnumerable<RewardItem> items) => Reserve(items);
    }

    /// <summary>Items held back from their targets until presented; dispose to release them without a presentation.</summary>
    public sealed class RewardReservation : IDisposable
    {
        private Action<RewardReservation> _release;

        /// <param name="items">The items held back.</param>
        /// <param name="release">Called once when disposed while still held; a service shows the real balance.</param>
        /// <param name="isUpcoming">True when the items were not granted yet as they were reserved.</param>
        public RewardReservation(IReadOnlyList<RewardItem> items, Action<RewardReservation> release,
            bool isUpcoming = false)
        {
            IsUpcoming = isUpcoming;
            Items = items ?? throw new ArgumentNullException(nameof(items));
            _release = release;
        }

        public IReadOnlyList<RewardItem> Items { get; }

        internal bool IsUpcoming { get; }

        /// <summary>False once presented or disposed.</summary>
        public bool IsHeld => _release != null;

        public void Dispose()
        {
            Action<RewardReservation> release = _release;
            _release = null;
            release?.Invoke(this);
        }

        internal void MarkPresented() => _release = null;
    }

    /// <summary>What to present: items already granted, where they start and which style shows them.</summary>
    public sealed class RewardPresentationRequest
    {
        /// <param name="fly">Changes the fly look for this request only, such as a bigger win's sound.</param>
        public RewardPresentationRequest(IEnumerable<RewardItem> items, RectTransform origin = null,
            string styleId = null, RewardFlyOverride fly = null)
        {
            Items = items?.Where(item => item != null && item.Amount > 0).ToArray()
                ?? throw new ArgumentNullException(nameof(items));
            Origin = origin;
            StyleId = styleId;
            Fly = fly;
        }

        /// <summary>Presents what <paramref name="reservation"/> holds back; nothing when it was already released.</summary>
        public RewardPresentationRequest(RewardReservation reservation, RectTransform origin = null,
            string styleId = null, RewardFlyOverride fly = null)
            : this(reservation?.IsHeld == true ? reservation.Items : Array.Empty<RewardItem>(), origin, styleId, fly)
        {
            Reservation = reservation ?? throw new ArgumentNullException(nameof(reservation));
        }

        /// <summary>The reservation whose items this presents; their targets already hold them.</summary>
        public RewardReservation Reservation { get; }

        public IReadOnlyList<RewardItem> Items { get; }

        /// <summary>Where the rewards appear, such as the amount on a win popup; null starts at the target.</summary>
        public RectTransform Origin { get; }

        /// <summary>The <see cref="IRewardPresentationStyle.Id"/> to use; empty uses the kind's, then the default.</summary>
        public string StyleId { get; }

        /// <summary>This request's fly look over the kind's and the default; null keeps them.</summary>
        public RewardFlyOverride Fly { get; }
    }
}
