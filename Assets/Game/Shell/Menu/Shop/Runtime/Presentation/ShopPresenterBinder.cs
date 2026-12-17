using System;
using Game.Persistent.IAP;
using Game.Rewards;
using Game.Tracking;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Shop
{
    /// <summary>Builds the Shop presenter; the packs come from the IAP pack processor's services.</summary>
    [DisallowMultipleComponent]
    public sealed class ShopPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private ShopView view;

        [SerializeField, Tooltip("The popup target; when it opened with a ShopRequest, that placement is reported.")]
        private ShopPopupNavigationTarget target;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Iap),
         Tooltip("The placement iap_show, iap_click and iap_purchase report when the Shop opens without a request.")]
        private string trackingPlacement = "shop";

        [SerializeField, TrackingPlacement(TrackingPlacementKind.ResourceEarn),
         Tooltip("The placement resource_earn reports for a pack bought in this Shop; empty reports the placement " +
            "that opened it.")]
        private string earnPlacement;

        private string _placement;

        /// <summary>
        /// The placement the Shop reports now: the one set with <see cref="UsePlacement"/>, else the request the popup
        /// opened with, else <c>trackingPlacement</c>.
        /// </summary>
        public string Placement => !string.IsNullOrEmpty(_placement) ? _placement
            : target != null && target.Current != null ? target.Current.Placement : trackingPlacement;

        /// <summary>
        /// Makes the Shop report <paramref name="placement"/> from its next show on, for a Shop shown outside its
        /// popup (a tab opened from a coin plus); empty goes back to the popup's request or <c>trackingPlacement</c>.
        /// </summary>
        public void UsePlacement(string placement) => _placement = placement;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Shop view is not assigned.");
            }

            view.ValidateConfiguration();
            IAPPackService packs = serviceProvider.GetService<IAPPackService>()
                ?? throw new InvalidOperationException("The Shop sells IAP packs: assign an IAP Pack Purchase " +
                    "Processor to the IAP Configuration.");
            return new ShopPresenter(view, serviceProvider.GetRequiredService<IIAPService>(), packs,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>(), serviceProvider.GetService<RewardsConfig>(),
                serviceProvider.GetService<IapPromotionTracking>(),
                () => Placement,
                serviceProvider.GetService<RewardIcons>(), earnPlacement,
                serviceProvider.GetService<IAPPackPurchases>());
        }
    }
}
