using System;
using Game.Persistent.IAP;
using Game.Tracking;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>Creates the <see cref="PackOfferPopupPresenter"/> for the popup prefab it sits on.</summary>
    [DisallowMultipleComponent]
    public sealed class PackOfferPopupPresenterBinder : PresenterBinder
    {
        [SerializeField] private PackOfferPopupView view;
        [SerializeField] private PackOfferPopupNavigationTarget navigationTarget;

        [SerializeField, Tooltip("The pack this popup sells; it must be in the game's IAP pack catalog.")]
        private IAPPack pack;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Iap),
         Tooltip("The placement reported when the popup opens without one.")]
        private string fallbackPlacement;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.ResourceEarn),
         Tooltip("The placement resource_earn reports for the pack bought here; empty reports the placement that " +
            "opened the popup.")]
        private string earnPlacement;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null || navigationTarget == null || pack == null)
            {
                throw new InvalidOperationException($"Pack offer popup '{name}' needs its view, navigation target " +
                    "and pack.");
            }

            view.ValidateConfiguration();
            PackOfferRow.Services services = PackOfferRow.Services.From(serviceProvider)
                ?? throw new InvalidOperationException("The pack offer popup sells IAP packs: assign an IAP Pack " +
                    "Purchase processor to the IAP configuration.");
            return new PackOfferPopupPresenter(view, navigationTarget, pack, services,
                serviceProvider.GetRequiredService<IUIPopupService>(), fallbackPlacement, earnPlacement);
        }
    }
}
