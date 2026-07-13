using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Loading
{
    public sealed class LoadingPresenter :
        Presenter<LoadingView>,
        ILoadingPresentation
    {
        private readonly ILoadingFlowHost _flowHost;

        public LoadingPresenter(
            LoadingView view,
            ILoadingFlowHost flowHost)
            : base(view)
        {
            _flowHost = flowHost
                ?? throw new ArgumentNullException(
                    nameof(flowHost));
        }

        protected override void OnInitialize()
        {
            View.Hide();
            _flowHost.Attach(this);
        }

        protected override void OnDispose()
        {
            _flowHost.Detach(this);
        }

        public UniTask ShowAsync(
            CancellationToken cancellationToken = default)
        {
            return View.ShowAsync(
                cancellationToken);
        }

        public UniTask HideAsync(
            CancellationToken cancellationToken = default)
        {
            return View.HideAsync(
                cancellationToken);
        }
    }
}