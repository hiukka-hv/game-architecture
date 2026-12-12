using System;
using Game.Persistent.IAP;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Shop
{
    [DisallowMultipleComponent]
    public sealed class ShopPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private ShopView view;

        [SerializeField]
        private IAPProductReference product;

        protected override IPresenter CreatePresenter(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException(
                    "Shop view is not assigned.");
            }

            view.ValidateConfiguration();
            return new ShopPresenter(
                view,
                serviceProvider.GetRequiredService<IIAPService>(),
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                product.RequireProductId(),
                serviceProvider.GetService(typeof(IGameEntitlement)) as IGameEntitlement);
        }
    }
}
