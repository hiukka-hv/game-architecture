using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.Analytics.Consent
{
    [DisallowMultipleComponent]
    public sealed class AnalyticsConsentPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private AnalyticsConsentView view;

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
                    "Analytics consent view is not assigned.");
            }

            return new AnalyticsConsentPresenter(
                view,
                serviceProvider.GetService<
                    IAnalyticsConsentRequirement>(),
                serviceProvider.GetService<
                    AnalyticsConsentPresentationConfig>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
