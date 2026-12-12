using System;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.ApplicationUi.Connectivity
{
    [DisallowMultipleComponent]
    public sealed class ConnectivityRequirementPresenterBinder :
        PresenterBinder
    {
        [SerializeField]
        private ConnectivityRequirementView view;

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
                    "Connectivity requirement view is not assigned.");
            }

            return new ConnectivityRequirementPresenter(
                view,
                serviceProvider.GetRequiredService<
                    IApplicationConnectivityRequirement>(),
                serviceProvider.GetRequiredService<
                    ConnectivityPresentationConfig>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
