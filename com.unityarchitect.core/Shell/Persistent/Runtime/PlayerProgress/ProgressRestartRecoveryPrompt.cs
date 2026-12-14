using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent
{
    /// <summary>
    /// Offers the player a retry when a progress load stopped after the old routes were released. Navigation is refused and
    /// input is suspended in that state, so without this prompt the player would stay on the loading screen.
    /// </summary>
    internal sealed class ProgressRestartRecoveryPrompt : ISceneServiceLifetime
    {
        private readonly GamePlayerProgressLoadFlow _load;
        private readonly GamePlayerProgressQaSessionService _qa;
        private readonly GameObject _host;
        private readonly ILogService _log;
        private readonly UnityBootFailureView _view;
        private UnityBootFailureOverlay _overlay;

        public ProgressRestartRecoveryPrompt(
            GamePlayerProgressLoadFlow load,
            GamePlayerProgressQaSessionService qa,
            GameObject host,
            ILogService logging,
            UnityBootFailureView view)
        {
            _view = view;
            _load = load ?? throw new ArgumentNullException(nameof(load));
            _qa = qa ?? throw new ArgumentNullException(nameof(qa));
            _host = host;
            _log = (logging ?? throw new ArgumentNullException(nameof(logging))).For<ProgressRestartRecoveryPrompt>();
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _load.RecoveryRequired += Show;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _load.RecoveryRequired -= Show;
            if (_overlay != null)
            {
                _overlay.Hide();
            }

            return UniTask.CompletedTask;
        }

        private void Show()
        {
            if (_host == null)
            {
                return;
            }

            if (_view == null)
            {
                _log.Error("Progress recovery needs the boot failure view from the Game Flow feature.");
                return;
            }

            _overlay = _view.Attach(_host);

            _overlay.ShowRecoverable(
                "Loading Error",
                "Your progress could not be loaded completely. Please try again.",
                () => RetryAsync().Forget());
        }

        // A failed retry raises RecoveryRequired again, which shows the prompt again.
        private async UniTaskVoid RetryAsync()
        {
            try
            {
                if (_qa.HasPendingReload)
                {
                    await _qa.RetryAsync();
                }
                else
                {
                    await _load.RetryAsync();
                }
            }
            catch (Exception exception)
            {
                _log.Error("Retrying the interrupted progress load failed.", exception);
            }
        }
    }
}
