using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.GameFlow;

namespace Game.Loading
{
    public sealed class LoadingPresenterBinder :
        PresenterBinder
    {
        [SerializeField]
        private LoadingView view;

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
                    "Loading view is not assigned.");
            }

            ILoadingFlowHost flowHost =
                serviceProvider
                    .GetRequiredService<ILoadingFlowHost>();

            return new LoadingPresenter(
                view,
                flowHost,
                serviceProvider.GetRequiredService<
                    IGameFlowProgress>());
        }
    }
}
