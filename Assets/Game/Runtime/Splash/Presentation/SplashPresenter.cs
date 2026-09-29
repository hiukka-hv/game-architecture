using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    public sealed class SplashPresenter :
        Presenter<SplashView>,
        ISplashPresentation
    {
        private readonly ISplashFlowHost _flowHost;
        private readonly SplashConfig _config;

        private float _fullyVisibleAt;

        public SplashPresenter(
            SplashView view,
            ISplashFlowHost flowHost,
            SplashConfig config)
            : base(view)
        {
            _flowHost = flowHost
                ?? throw new ArgumentNullException(nameof(flowHost));

            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        protected override void OnInitialize()
        {
            _config.Validate();

            View.ApplyBranding(_config.ApplicationIcon);
            View.Hide();

            _flowHost.Attach(this);
        }

        protected override void OnDispose()
        {
            _flowHost.Detach(this);
            View.Hide();
        }

        public async UniTask PlayEnterAsync(
            CancellationToken cancellationToken = default)
        {
            await View.PlayEnterAsync(
                cancellationToken);

            _fullyVisibleAt = Time.realtimeSinceStartup;
        }

        public async UniTask PlayExitAsync(
            CancellationToken cancellationToken = default)
        {
            float elapsed =
                Time.realtimeSinceStartup -
                _fullyVisibleAt;

            float remaining =
                _config.MinimumDisplayDuration -
                elapsed;

            if (remaining > 0f)
            {
                await UniTask.Delay(
                    TimeSpan.FromSeconds(remaining),
                    DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            await View.PlayExitAsync(
                cancellationToken);
        }
    }
}
