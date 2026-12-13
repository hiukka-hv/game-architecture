using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class SoundSettingsPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private SoundSettingsView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Sound settings view is not assigned.");
            }

            return new SoundSettingsPresenter(
                view,
                serviceProvider.GetRequiredService<GameSettings>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
