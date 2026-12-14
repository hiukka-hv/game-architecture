using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Logging;

[assembly: InternalsVisibleTo("UnityArchitect.Game.Tests")]
[assembly: InternalsVisibleTo("UnityArchitect.Game.Template.Tests")]
[assembly: InternalsVisibleTo("UnityArchitect.Game.Editor")]

namespace Game.Bootstrap
{
    internal sealed class UnityBootFailureHandler :
        IGameFlowFailureHandler
    {
        private readonly UnityApplicationContext _context;
        private readonly ITransitionService _transitionService;
        private readonly ILogService _logging;
        private readonly UnityBootFailureView _view;

        public UnityBootFailureHandler(
            UnityApplicationContext context,
            ITransitionService transitionService,
            ILogService logging,
            UnityBootFailureView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));

            _context = context
                ?? throw new ArgumentNullException(nameof(context));

            _transitionService = transitionService
                ?? throw new ArgumentNullException(
                    nameof(transitionService));

            _logging = logging
                ?.ForSource("Bootstrap")
                ?? throw new ArgumentNullException(nameof(logging));
        }

        public async UniTask HandleAsync(
            GameFlowFailure failure,
            CancellationToken cancellationToken = default)
        {
            if (failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }

            if (failure.WillRetry || failure.WillContinue)
            {
                return;
            }

            if (!await TryCoverAsync(cancellationToken))
            {
                return;
            }

            await ShowFailureOverlayAsync(cancellationToken);
        }

        /// <summary>Covers the screen immediately; false when the caller canceled the failure handling.</summary>
        private async UniTask<bool> TryCoverAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _transitionService.CoverAsync(
                    0f,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                LogFailure(
                    "Startup transition failed while handling a boot failure.",
                    exception);
            }

            return true;
        }

        private async UniTask ShowFailureOverlayAsync(CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.SwitchToMainThread(
                    cancellationToken);

                _view.Attach(_context.Host).Show(
                    "Unable to start the game. Please restart and try again.");
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                LogFailure(
                    "Startup failure overlay could not be shown.",
                    exception);
            }
        }

        private void LogFailure(
            string message,
            Exception exception)
        {
            try
            {
                _logging.Error(message, exception);
            }
            catch
            {
                Debug.LogException(exception);
            }
        }
    }
}
