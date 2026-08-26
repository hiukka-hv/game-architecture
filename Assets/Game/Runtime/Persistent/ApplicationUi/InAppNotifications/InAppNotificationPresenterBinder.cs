using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Pooling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [DisallowMultipleComponent]
    public sealed class InAppNotificationPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private InAppNotificationView bannerTemplate;

        [SerializeField]
        private InAppNotificationView toastTemplate;

        [SerializeField]
        private RectTransform bannerContainer;

        [SerializeField]
        private RectTransform toastContainer;

        protected override IPresenter CreatePresenter(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (bannerTemplate == null || toastTemplate == null)
            {
                throw new InvalidOperationException(
                    "Notification banner and toast templates must be assigned.");
            }

            if (bannerContainer == null || toastContainer == null)
            {
                throw new InvalidOperationException(
                    "Notification banner and toast containers must be assigned.");
            }

            return new InAppNotificationPresenter(
                bannerTemplate,
                toastTemplate,
                bannerContainer,
                toastContainer,
                serviceProvider.GetRequiredService<
                    InAppNotificationService>(),
                serviceProvider.GetRequiredService<
                    InAppNotificationConfig>(),
                serviceProvider.GetRequiredService<IObjectPoolFactory>());
        }
    }
}
