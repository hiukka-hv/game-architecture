using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [DisallowMultipleComponent]
    public sealed class InAppNotificationPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private InAppNotificationView bannerView;

        [SerializeField]
        private InAppNotificationView toastView;

        protected override IPresenter CreatePresenter(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (bannerView == null || toastView == null)
            {
                throw new InvalidOperationException(
                    "Notification banner and toast views must be assigned.");
            }

            return new InAppNotificationPresenter(
                bannerView,
                toastView,
                serviceProvider.GetRequiredService<
                    InAppNotificationService>());
        }
    }
}
