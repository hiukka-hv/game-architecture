using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    public sealed class SplashPresenterBinder :
        PresenterBinder
    {
        [SerializeField]
        private SplashView view;

        protected override IPresenter CreatePresenter(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException(
                    "Splash view is not assigned.");
            }

            ISplashFlowHost flowHost =
                serviceProvider
                    .GetRequiredService<ISplashFlowHost>();

            SplashConfig config =
                serviceProvider
                    .GetRequiredService<SplashConfig>();

            return new SplashPresenter(
                view,
                flowHost,
                config);
        }
    }
}