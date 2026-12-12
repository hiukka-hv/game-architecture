using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Async;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    internal sealed class GamePlayerProgressLoadFlow
    {
        private readonly GamePlayerProgressService _progress;
        private IApplicationRouteRestart _routes;
        private GamePlayerProgressService.Reload _reload;

        public GamePlayerProgressLoadFlow(GamePlayerProgressService progress)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        }

        /// <summary>Raised when a load stopped after the old routes were released, so only a retry can continue.</summary>
        internal event Action RecoveryRequired;

        public bool IsBusy { get; private set; }
        public bool HasPendingReload => _reload != null;

        public Task LoadSavedAsync(IApplicationRouteRestart routes,
            CancellationToken cancellationToken = default)
        {
            return RunAsync(routes, token => _progress.PrepareReloadAsync(token), cancellationToken);
        }

        public Task SwitchProfileAsync(IApplicationRouteRestart routes, PlayerProgressProfile targetProfile,
            CancellationToken cancellationToken = default)
        {
            if (targetProfile == null)
            {
                throw new ArgumentNullException(nameof(targetProfile));
            }
            return RunAsync(routes, token => _progress.PrepareReloadAsync(targetProfile, token), cancellationToken);
        }

        public Task LoadCloudAsync(IApplicationRouteRestart routes, PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, PlayerProgressCloudReference reference,
            PlayerProgressSession expectedSession, long expectedRevision, CancellationToken cancellationToken)
        {
            return RunAsync(routes, token => _progress.PrepareCloudReloadAsync(profile, snapshot, reference,
                expectedSession, expectedRevision, token), cancellationToken);
        }

        internal Task LoadQaCopyAsync(IApplicationRouteRestart routes, PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return RunAsync(routes, token => _progress.PrepareQaReloadAsync(profile, snapshot, token),
                cancellationToken);
        }

        private async Task RunAsync(IApplicationRouteRestart routes,
            Func<CancellationToken, Task<GamePlayerProgressService.Reload>> prepare,
            CancellationToken cancellationToken = default)
        {
            if (routes == null)
            {
                throw new ArgumentNullException(nameof(routes));
            }
            if (IsBusy || HasPendingReload)
            {
                throw new InvalidOperationException("Finish or retry the current progress load first.");
            }
            IsBusy = true;
            _routes = routes;
            try
            {
                await routes.RestartAsync(
                    async token => _reload = await prepare(token),
                    token => _progress.ReplaceSessionAsync(_reload, token).AsUniTask(),
                    cancellationToken);
                _progress.CompleteReload(_reload);
                _reload = null;
            }
            catch (Exception failure)
            {
                if (!routes.IsRestartPending && _reload != null)
                {
                    try
                    {
                        await _progress.CancelReloadAsync(_reload);
                        _reload = null;
                    }
                    catch (Exception cleanupFailure)
                    {
                        throw new AggregateException("Progress transition and rollback failed.", failure, cleanupFailure);
                    }
                }
                throw;
            }
            finally
            {
                IsBusy = false;
                NotifyIfRecoveryRequired();
            }
        }

        private void NotifyIfRecoveryRequired()
        {
            if (_reload != null && _routes.IsRestartPending)
            {
                SafeEventInvoker.InvokeSafely(RecoveryRequired, null);
            }
        }

        public async Task RetryAsync(CancellationToken cancellationToken = default)
        {
            if (IsBusy || _reload == null || _routes == null)
            {
                throw new InvalidOperationException("There is no interrupted progress load to retry.");
            }
            IsBusy = true;
            try
            {
                if (_routes.IsRestartPending)
                {
                    await _routes.RetryRestartAsync(cancellationToken);
                    _progress.CompleteReload(_reload);
                }
                else
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await _progress.CancelReloadAsync(_reload);
                }
                _reload = null;
            }
            catch (Exception failure)
            {
                if (!_routes.IsRestartPending && _reload != null)
                {
                    try
                    {
                        await _progress.CancelReloadAsync(_reload);
                        _reload = null;
                    }
                    catch (Exception cleanupFailure)
                    {
                        throw new AggregateException("Progress transition and rollback failed.", failure, cleanupFailure);
                    }
                }
                throw;
            }
            finally
            {
                IsBusy = false;
                NotifyIfRecoveryRequired();
            }
        }
    }
}
