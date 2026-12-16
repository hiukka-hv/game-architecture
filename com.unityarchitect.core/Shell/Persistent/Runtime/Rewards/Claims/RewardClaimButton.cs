using System;
using System.Collections.Generic;
using System.Linq;
using Game.Tracking;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Rewards
{
    /// <summary>
    /// A button that pays the rewards set on it through <see cref="RewardClaims"/>: the rewards fly from the button
    /// (or its origin) into their counters with this button's look. A rewarded ad placement makes it a "watch an ad
    /// for ×N" button. With a grant id it pays once and stays off after. List it in the screen's ViewRoot binders.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RewardClaimButton : PresenterBinder
    {
        [SerializeField, Tooltip("The button; it must implement IActionButtonView.")]
        private MonoBehaviour button;

        [SerializeField]
        private List<RewardEntry> rewards = new List<RewardEntry>();

        [SerializeField, RewardSourceId, Tooltip("Why the reward is given, the earn reason in analytics.")]
        private string source = RewardSource.Gift;

        [SerializeField, Tooltip("Makes it pay once, such as tutorial_gift; empty pays on every tap.")]
        private string grantId = string.Empty;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.ResourceEarn),
         Tooltip("Where it is earned, for resource_earn.")]
        private string placement = string.Empty;

        [SerializeField, Tooltip("Where the rewards fly from; empty uses this button.")]
        private RectTransform origin;

        [SerializeField, RewardPresentationStyleId, Tooltip("Empty uses the kind's style, then the default.")]
        private string style = string.Empty;

        [SerializeField, Tooltip("This button's fly look over the kind's and the default.")]
        private RewardFlyOverride fly = new RewardFlyOverride();

        [SerializeField, AdvertisingPlacementId(AdvertisingBehavior.Rewarded),
         Tooltip("A rewarded ad the player watches first; empty pays without an ad.")]
        private string adPlacement = string.Empty;

        [SerializeField, Min(1), Tooltip("With an ad: the rewards are paid this many times.")]
        private long adMultiplier = 2;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Ad), Tooltip("With an ad: where it shows.")]
        private string adTrackingPlacement = string.Empty;

        [SerializeField, Tooltip("Raised after the rewards are paid.")]
        private UnityEvent claimed = new UnityEvent();

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            IActionButtonView view = button as IActionButtonView
                ?? throw new InvalidOperationException($"Reward claim button '{name}' needs a button that " +
                                                       $"implements {nameof(IActionButtonView)}.");
            return new RewardClaimButtonPresenter(new RewardClaimButtonPresenter.ButtonView(view),
                serviceProvider.GetRequiredService<RewardClaims>(), serviceProvider.GetRequiredService<ILogService>(),
                CreateClaim(), () => claimed.Invoke());
        }

        private RewardClaim CreateClaim()
        {
            RewardItem[] items = rewards.Where(reward => reward != null).Select(reward => reward.ToItem()).ToArray();
            RewardAdBonus bonus = string.IsNullOrEmpty(adPlacement)
                ? null
                : new RewardAdBonus(adPlacement, adMultiplier, adTrackingPlacement);
            return new RewardClaim(items, source, grantId, placement,
                origin != null ? origin : (RectTransform)transform, style, fly, bonus);
        }
    }
}
