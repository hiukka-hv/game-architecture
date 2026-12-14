using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class PrivacySettingsPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private PrivacySettingsView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Privacy settings view is not assigned.");
            }

            return new PrivacySettingsPresenter(
                view,
                serviceProvider.GetService<IAdvertisingConsentService>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
