using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Loading
{
    public sealed class LoadingPresenter :
        Presenter<LoadingView>,
        ILoadingPresentation
    {
        private readonly ILoadingFlowHost _flowHost;
        private readonly IGameFlowProgress _progress;

        public LoadingPresenter(
            LoadingView view,
            ILoadingFlowHost flowHost,
            IGameFlowProgress progress)
            : base(view)
        {
            _flowHost = flowHost
                ?? throw new ArgumentNullException(
                    nameof(flowHost));
            _progress = progress
                ?? throw new ArgumentNullException(nameof(progress));
        }

        protected override void OnInitialize()
        {
            View.Hide();
            _progress.Changed += OnProgressChanged;
            OnProgressChanged();
            _flowHost.Attach(this);
        }

        protected override void OnDispose()
        {
            _progress.Changed -= OnProgressChanged;
            _flowHost.Detach(this);
            View.Hide();
        }

        private void OnProgressChanged()
        {
            GameFlowDisplayProgressSnapshot snapshot =
                _progress.GetDisplaySnapshot();

            View.SetProgress(
                snapshot.OverallProgress,
                snapshot.CurrentMessage);
        }

        public void SetProgress(
            float progress,
            string message = null)
        {
            View.SetProgress(progress, message);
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
