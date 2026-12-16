using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Picks the style and the target of each item and keeps the target's number right: it holds the item before
    /// the style plays and lands what is left when it ends, cancelled or not. Items without a target wait in memory
    /// for the next one of their kind; the balance is already saved, so a closed app only loses the animation.
    /// </summary>
    public sealed class RewardPresentationService : IRewardPresentationService, IRewardTargetRegistry
    {
        private const int MaxWaiting = 32;

        private readonly RewardsConfig _config;
        private readonly IReadOnlyList<IRewardPresentationStyle> _styles;
        private readonly List<IRewardTarget> _targets = new List<IRewardTarget>();
        private readonly RewardIcons _icons;
        private readonly List<(RewardItem Item, string Style, RewardFlyOverride Fly)> _waiting =
            new List<(RewardItem, string, RewardFlyOverride)>();
        private readonly List<RewardReservation> _reservations = new List<RewardReservation>();

        /// <param name="icons">The icon of every kind; without it only currencies have one.</param>
        public RewardPresentationService(RewardsConfig config, IEnumerable<IRewardPresentationStyle> styles,
            RewardIcons icons = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _icons = icons;
            _styles = styles?.Where(style => style != null).ToArray() ?? Array.Empty<IRewardPresentationStyle>();
        }

        /// <summary>The style ids this service can play, for checks and the Inspector.</summary>
        public IEnumerable<string> StyleIds => _styles.Select(style => style.Id);

        public UniTask PresentAsync(RewardPresentationRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            bool held = request.Reservation != null && _reservations.Remove(request.Reservation);
            request.Reservation?.MarkPresented();
            var plays = new List<UniTask>();
            foreach (RewardItem item in request.Items)
            {
                IRewardTarget target = Find(item.Kind);
                if (held)
                {
                    // Every other counter of the kind held it too; they show the real balance now.
                    ReceiveAll(item, except: target);
                }

                if (target == null)
                {
                    Wait(item, request.StyleId, request.Fly);
                    continue;
                }

                plays.Add(PlayAsync(item, target, request.Origin, request.StyleId, request.Fly, !held,
                    cancellationToken));
            }

            return UniTask.WhenAll(plays);
        }

        public RewardReservation Reserve(IEnumerable<RewardItem> items)
        {
            RewardItem[] held = items?.Where(item => item != null && item.Amount > 0).ToArray()
                ?? throw new ArgumentNullException(nameof(items));
            var reservation = new RewardReservation(held, Release);
            _reservations.Add(reservation);
            foreach (RewardItem item in held)
            {
                foreach (IRewardTarget target in _targets.Where(target => target.Kind == item.Kind).ToArray())
                {
                    target.Hold(item.Amount);
                }
            }

            return reservation;
        }

        private void Release(RewardReservation reservation)
        {
            if (_reservations.Remove(reservation))
            {
                foreach (RewardItem item in reservation.Items)
                {
                    ReceiveAll(item, except: null);
                }
            }
        }

        private void ReceiveAll(RewardItem item, IRewardTarget except)
        {
            foreach (IRewardTarget target in _targets.Where(target => target.Kind == item.Kind).ToArray())
            {
                if (!ReferenceEquals(target, except))
                {
                    target.Receive(item.Amount);
                }
            }
        }

        public IDisposable Register(IRewardTarget target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            _targets.Add(target);
            long reserved = _reservations.SelectMany(reservation => reservation.Items)
                .Where(item => item.Kind == target.Kind).Sum(item => item.Amount);
            if (reserved > 0)
            {
                target.Hold(reserved);
            }

            var arrived = _waiting.Where(waiting => waiting.Item.Kind == target.Kind).ToArray();
            _waiting.RemoveAll(waiting => waiting.Item.Kind == target.Kind);
            foreach ((RewardItem item, string style, RewardFlyOverride fly) in arrived)
            {
                PlayAsync(item, target, null, style, fly, true, CancellationToken.None).Forget(Debug.LogException);
            }

            return new Lease(this, target);
        }

        // The latest target of the kind that is on screen: a popup's counter covers the menu's.
        private IRewardTarget Find(string kind)
        {
            for (int index = _targets.Count - 1; index >= 0; index--)
            {
                IRewardTarget target = _targets[index];
                if (target.Kind == kind && target.Anchor != null)
                {
                    return target;
                }
            }

            return null;
        }

        // Only currencies wait: they have a counter somewhere; other kinds (boosters…) show where they are used.
        private void Wait(RewardItem item, string style, RewardFlyOverride fly)
        {
            if (_config.CurrencyIds.Contains(item.Kind) && _waiting.Count < MaxWaiting)
            {
                _waiting.Add((item, style, fly));
            }
        }

        private async UniTask PlayAsync(RewardItem item, IRewardTarget target, RectTransform origin, string styleId,
            RewardFlyOverride fly, bool hold, CancellationToken cancellationToken)
        {
            if (hold)
            {
                target.Hold(item.Amount);
            }

            Sprite icon = _icons != null ? _icons.IconOf(item.Kind) : _config.IconOf(item.Kind);
            var context = new RewardPresentationContext(item, target, origin, icon, fly);
            try
            {
                IRewardPresentationStyle style = Resolve(_config.Presentation.StyleOf(item.Kind, styleId));
                if (style != null)
                {
                    await style.PlayAsync(context, cancellationToken);
                }
            }
            finally
            {
                context.Receive(context.Remaining);
            }
        }

        private IRewardPresentationStyle Resolve(string styleId)
        {
            string id = string.IsNullOrEmpty(styleId) ? _config.Presentation.DefaultStyle : styleId;
            return _styles.FirstOrDefault(style => style.Id == id) ??
                   _styles.FirstOrDefault(style => style.Id == _config.Presentation.DefaultStyle);
        }

        private sealed class Lease : IDisposable
        {
            private RewardPresentationService _owner;
            private readonly IRewardTarget _target;

            public Lease(RewardPresentationService owner, IRewardTarget target)
            {
                _owner = owner;
                _target = target;
            }

            public void Dispose()
            {
                _owner?._targets.Remove(_target);
                _owner = null;
            }
        }
    }
}
