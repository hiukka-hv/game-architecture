using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class NextLevelLabelPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private NextLevelLabelView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Next level label view is not assigned.");
            }

            view.ValidateConfiguration();
            return new NextLevelLabelPresenter(view, serviceProvider.GetRequiredService<ILevelContinuation>(),
                serviceProvider.GetRequiredService<ILocalizationService>());
        }
    }
}
