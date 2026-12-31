using System;
using Game.Persistent.ApplicationUi.InAppNotifications;
using Game.Persistent.IAP;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityEngine;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class RestorePurchasesPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private RestorePurchasesView view;

        [SerializeField, Tooltip("Where the row shows. Google Play hands back owned packs by itself on every start.")]
        private RestorePurchasesStores showOn = RestorePurchasesStores.AppleOnly;

        [SerializeField, Min(0f),
         Tooltip("Seconds to wait for restored packs after the store reports success, before saying there are none.")]
        private float claimWaitSeconds = 3f;

        [SerializeField]
        private RestorePurchasesMessages messages = new RestorePurchasesMessages();

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Restore purchases view is not assigned.");
            }

            view.ValidateConfiguration();
            return new RestorePurchasesPresenter(view, serviceProvider.GetService<IIAPService>(),
                serviceProvider.GetService<IAPPackClaims>(),
                serviceProvider.GetRequiredService<IInAppNotificationService>(), messages,
                TimeSpan.FromSeconds(claimWaitSeconds), IsOffered(showOn, IsAppleTarget),
                serviceProvider.GetRequiredService<ILogService>());
        }

        internal static bool IsOffered(RestorePurchasesStores stores, bool isApple) =>
            stores == RestorePurchasesStores.All || isApple;

        private static bool IsAppleTarget =>
#if UNITY_IOS || UNITY_STANDALONE_OSX
            true;
#else
            false;
#endif
    }
}
