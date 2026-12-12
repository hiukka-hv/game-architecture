using System;
using Game.Persistent;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class AccountSettingsPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private AccountSettingsView view;

        [SerializeField]
        private AccountObservationConfig observation = new AccountObservationConfig();

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (view == null)
            {
                throw new InvalidOperationException("Account Settings view is not assigned.");
            }
            return new AccountSettingsPresenter(view,
                serviceProvider.GetService(typeof(GamePlayerAccountService)) as GamePlayerAccountService,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetService(typeof(GamePlayerCloudProgressService)) as GamePlayerCloudProgressService,
                serviceProvider.GetService(typeof(IApplicationRouteRestart)) as IApplicationRouteRestart, observation);
        }
    }
}
