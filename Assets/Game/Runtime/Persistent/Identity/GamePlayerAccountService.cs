using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent
{
    internal sealed class GamePlayerAccountService : ISceneServiceLifetime
    {
        private readonly IPlayerAuthenticationService _authentication;
        private readonly Func<Task> _start;
        private readonly Func<string> _unavailableReason;
        private readonly Func<CancellationToken, Task<bool>> _checkpoint;
        private readonly GameLoginProviderConfig _config;
        private readonly IReadOnlyList<GameLoginProviderCatalog.Provider> _configuredProviders;
        private readonly GameLoginProviderCatalog _catalog;
        private readonly string _hostId;
        private readonly TimeSpan _restoreTimeout;
        private readonly TimeSpan _commandTimeout;
        private readonly ILogService _logging;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private Task _startup;
        private Task _operation;
        private Task _shutdown;
        private bool _isStarted;
        private bool _isTransitioning;
        private bool _isStopping;
        private string _messageKey = "ui.account.not_started";
        private bool _requiresSignOut;
        private GamePlayerCloudProgressService _cloudProgress;
        private GamePlayerCloudAutoSaveService _autoSave;
        private CancellationTokenSource _activeAttempt;
        private bool _cancelRequested;
        private bool _isRestoring;
        private bool _canRetryRestore;

        internal GamePlayerAccountDiagnostic LastDiagnostic { get; private set; }

        internal void ConfigureProgress(GamePlayerCloudProgressService progress, GamePlayerCloudAutoSaveService autoSave)
        {
            _cloudProgress = progress;
            _autoSave = autoSave;
        }

        internal void CancelSignIn()
        {
            _cancelRequested = true;
            _activeAttempt?.Cancel();
            _messageKey = "ui.account.canceled";
        }

        internal GamePlayerAccountService(IPlayerAuthenticationService authentication, Func<Task> start,
            Func<string> unavailableReason, Func<CancellationToken, Task<bool>> checkpoint,
            GameLoginProviderConfig config, GameLoginProviderCatalog catalog, string hostId,
            PlayerAccountTimingConfig timing = null, ILogService logging = null)
        {
            _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _start = start ?? throw new ArgumentNullException(nameof(start));
            _unavailableReason = unavailableReason ?? throw new ArgumentNullException(nameof(unavailableReason));
            _checkpoint = checkpoint ?? throw new ArgumentNullException(nameof(checkpoint));
            _config = config;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _hostId = hostId;
            PlayerAccountTimingConfig policy = timing ?? new PlayerAccountTimingConfig();
            policy.Validate();
            _restoreTimeout = policy.RestoreTimeout;
            _commandTimeout = policy.CommandTimeout;
            _logging = logging;
        }

        internal GamePlayerAccountService(IPlayerAuthenticationService authentication, Func<Task> start,
            Func<string> unavailableReason, Func<CancellationToken, Task<bool>> checkpoint,
            IReadOnlyList<GameLoginProviderCatalog.Provider> providers, string hostId,
            PlayerAccountTimingConfig timing = null, ILogService logging = null)
            : this(authentication, start, unavailableReason, checkpoint, null,
                new GameLoginProviderCatalog(providers), hostId, timing, logging)
        {
            _configuredProviders = new List<GameLoginProviderCatalog.Provider>(providers).AsReadOnly();
        }

        internal GamePlayerAccountSnapshot Capture()
        {
            bool isBusy = _isTransitioning || _operation != null && !_operation.IsCompleted || _authentication.IsBusy ||
                _startup != null && !_startup.IsCompleted || _cloudProgress?.IsBusy == true;
            PlayerAuthenticationSession session = _isStopping ? null : _authentication.CurrentSession;
            string reason = _unavailableReason();
            Func<GameLoginProviderCatalog.Provider, GameLoginProviderSelection.Availability> availability = provider =>
                {
                    string unavailable = _authentication.RequiresRecovery
                        ? "Account services need recovery. Restart the session." : reason;
                    if (string.IsNullOrEmpty(unavailable) && (!_isStarted || _isStopping))
                    {
                        unavailable = "Account services are not ready.";
                    }
                    if (string.IsNullOrEmpty(unavailable) && !HasProvider(provider.Id))
                    {
                        unavailable = "The configured sign-in adapter is not available.";
                    }
                    return string.IsNullOrEmpty(unavailable)
                        ? new GameLoginProviderSelection.Availability(GameLoginProviderSelection.State.Ready)
                        : new GameLoginProviderSelection.Availability(
                            GameLoginProviderSelection.State.Unavailable, unavailable);
                };
            GameLoginProviderSelection selection = _configuredProviders == null
                ? GameLoginProviderSelection.Create(_config, _catalog, _hostId, availability)
                : GameLoginProviderSelection.Create(_configuredProviders, _hostId, availability);
            bool isCleanupPending = _messageKey == "ui.account.cleanup_pending";
            bool hasEndedSession = session == null && _messageKey == "ui.account.signed_in";
            string key = _cancelRequested && isBusy ? "ui.account.cleanup_pending" :
                _authentication.RequiresRecovery ? "ui.account.recovery" :
                isBusy ? _isRestoring ? "ui.account.restoring" :
                    isCleanupPending ? "ui.account.cleanup_pending" : "ui.account.busy" :
                !string.IsNullOrEmpty(reason) ? "ui.account.unavailable" :
                isCleanupPending ? "ui.account.canceled" :
                hasEndedSession ? "ui.account.session_ended" : _messageKey;
            return new GamePlayerAccountSnapshot(session, isBusy,
                !isBusy && !_isStopping && !_authentication.RequiresRecovery &&
                _cloudProgress?.BlocksAccountChange != true && (session != null || _requiresSignOut),
                key, selection.Choices, _canRetryRestore && !isBusy && !_isStopping, _isRestoring);
        }

        internal void Start()
        {
            if (!_isStopping && _startup == null)
            {
                StartOwned(ref _startup, StartCoreAsync);
                if (!_isStopping)
                {
                    _autoSave?.Start();
                }
            }
        }

        internal Task SignInAsync(string providerId, CancellationToken token)
        {
            GamePlayerAccountSnapshot snapshot = Capture();
            if (_isStopping || snapshot.IsBusy || snapshot.Session != null || _requiresSignOut)
            {
                return Task.CompletedTask;
            }
            bool canSignIn = false;
            foreach (GameLoginProviderSelection.Choice choice in snapshot.Choices)
            {
                canSignIn |= choice.ProviderId == providerId && choice.CanSignIn;
            }
            if (!canSignIn || _authentication.RequiresRecovery)
            {
                return Task.CompletedTask;
            }
            _cancelRequested = false;
            return StartOwned(ref _operation, () => ExecuteAsync("SignIn", ct => _authentication.SignInAsync(providerId, ct), token));
        }

        internal Task SignOutAsync(CancellationToken token)
        {
            if (!Capture().CanSignOut)
            {
                return Task.CompletedTask;
            }
            return StartOwned(ref _operation, () => ExecuteAsync("SignOut", ct => _authentication.SignOutAsync(ct), token));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown == null)
            {
                _isStopping = true;
                StartOwned(ref _shutdown, ShutdownCoreAsync);
            }
            return _shutdown.AsUniTask();
        }

        private static Task StartOwned(ref Task owner, Func<Task> operation)
        {
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            owner = completion.Task;
            _ = CompleteOwnedAsync(operation, completion);
            return completion.Task;
        }

        private static async Task CompleteOwnedAsync(Func<Task> operation, TaskCompletionSource<bool> completion)
        {
            try
            {
                await operation();
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task StartCoreAsync()
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            try
            {
                await _start();
                _isStarted = !_isStopping;
                _messageKey = "ui.account.guest";
                if (!_isStopping && string.IsNullOrEmpty(_unavailableReason()))
                {
                    await RestoreCoreAsync(_lifetime.Token);
                }
            }
            catch (Exception exception)
            {
                _messageKey = "ui.account.unavailable";
                RecordFailure("Startup", "Initialize", exception, elapsed);
            }
        }

        internal Task RetryRestoreAsync(CancellationToken token)
        {
            if (!Capture().CanRetryRestore)
            {
                return Task.CompletedTask;
            }
            return StartOwned(ref _operation, () => RestoreCoreAsync(token));
        }

        private async Task RestoreCoreAsync(CancellationToken token)
        {
            if (!(_authentication is IPlayerAuthenticationSessionRestorer restorer))
            {
                return;
            }
            _isRestoring = true;
            _canRetryRestore = false;
            _cancelRequested = false;
            _messageKey = "ui.account.restoring";
            Stopwatch elapsed = Stopwatch.StartNew();
            using (CancellationTokenSource attempt = CancellationTokenSource.CreateLinkedTokenSource(
                token, _lifetime.Token))
            {
                _activeAttempt = attempt;
                attempt.CancelAfter(_restoreTimeout);
                try
                {
                    PlayerAuthenticationResult result = await restorer.RestoreSessionAsync(attempt.Token);
                    if (_isStopping)
                    {
                        return;
                    }
                    _requiresSignOut = false;
                    switch (result.Outcome)
                    {
                        case PlayerAuthenticationOutcome.SignedIn:
                            _messageKey = "ui.account.signed_in";
                            if (_cloudProgress != null)
                            {
                                await _cloudProgress.CheckAsync(attempt.Token);
                            }
                            break;
                        case PlayerAuthenticationOutcome.NoSavedSession:
                            _messageKey = "ui.account.guest";
                            break;
                        case PlayerAuthenticationOutcome.SessionExpired:
                            _messageKey = "ui.account.session_expired";
                            break;
                        default:
                            _requiresSignOut = true;
                            _canRetryRestore = true;
                            _messageKey = "ui.account.restore_unavailable";
                            break;
                    }
                }
                catch (Exception exception)
                {
                    _requiresSignOut = true;
                    _canRetryRestore = true;
                    _messageKey = "ui.account.restore_unavailable";
                    RecordFailure("Restore", "RestoreSession", exception, elapsed);
                }
                finally
                {
                    _activeAttempt = null;
                    _isRestoring = false;
                }
            }
        }

        private async Task ExecuteAsync(string command,
            Func<CancellationToken, Task<PlayerAuthenticationResult>> action, CancellationToken token)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            string stage = "Checkpoint";
            _isTransitioning = true;
            using (CancellationTokenSource attempt = CancellationTokenSource.CreateLinkedTokenSource(
                token, _lifetime.Token))
            {
                _activeAttempt = attempt;
                attempt.CancelAfter(_commandTimeout);
                try
                {
                    attempt.Token.ThrowIfCancellationRequested();
                    if (!await _checkpoint(attempt.Token))
                    {
                        _messageKey = "ui.account.local_save_failed";
                        return;
                    }
                    attempt.Token.ThrowIfCancellationRequested();
                    stage = "Authentication";
                    PlayerAuthenticationResult result = await action(attempt.Token);
                    _requiresSignOut = result.Outcome == PlayerAuthenticationOutcome.RequiresSignOut;
                    _messageKey = GetMessageKey(result.Outcome);

                    if (result.Outcome == PlayerAuthenticationOutcome.SignedIn && _cloudProgress != null)
                    {
                        stage = "CloudCheck";
                        await _cloudProgress.CheckAsync(attempt.Token);
                    }
                    else if (result.Outcome == PlayerAuthenticationOutcome.SignedOut)
                    {
                        _canRetryRestore = false;
                        _cloudProgress?.Reset();
                    }
                }
                catch (OperationCanceledException exception)
                {
                    _messageKey = "ui.account.canceled";
                    RecordFailure(command, stage, exception, elapsed);
                }
                catch (Exception exception)
                {
                    _messageKey = "ui.account.failed";
                    RecordFailure(command, stage, exception, elapsed);
                }
                finally
                {
                    _isTransitioning = false;
                    _activeAttempt = null;
                }
            }
        }

        private static string GetMessageKey(PlayerAuthenticationOutcome outcome)
        {
            switch (outcome)
            {
                case PlayerAuthenticationOutcome.SignedIn:
                    return "ui.account.signed_in";
                case PlayerAuthenticationOutcome.SignedOut:
                    return "ui.account.signed_out";
                case PlayerAuthenticationOutcome.Canceled:
                    return "ui.account.canceled";
                case PlayerAuthenticationOutcome.CleanupPending:
                    return "ui.account.cleanup_pending";
                case PlayerAuthenticationOutcome.RequiresSignOut:
                    return "ui.account.sign_out_first";
                default:
                    return "ui.account.failed";
            }
        }

        private void RecordFailure(string operation, string stage,
            Exception exception, Stopwatch elapsed)
        {
            LastDiagnostic = new GamePlayerAccountDiagnostic(
                operation, stage, elapsed.ElapsedMilliseconds, exception);
            try
            {
                LogLevel level = exception is OperationCanceledException
                    ? LogLevel.Information : LogLevel.Warning;
                if (_logging != null && _logging.IsEnabled(level))
                {
                    if (exception is OperationCanceledException)
                    {
                        _logging.Log(level, LastDiagnostic.ToString());
                    }
                    else
                    {
                        _logging.Log(level, LastDiagnostic.ToString(), exception);
                    }
                }
            }
            catch (Exception)
            {
                // A failing log sink must not change the outcome of the account operation being reported.
            }
        }

        private bool HasProvider(string id)
        {
            foreach (string provider in _authentication.ProviderIds)
            {
                if (provider == id)
                {
                    return true;
                }
            }
            return false;
        }

        private async Task ShutdownCoreAsync()
        {
            List<Exception> failures = new List<Exception>();
            try
            {
                _lifetime.Cancel();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            await DrainAsync(() => _startup, failures);
            await DrainAsync(() => _operation, failures);
            await DrainAsync(() => _autoSave?.CloseAsync(), failures);
            await DrainAsync(() => _cloudProgress?.CloseAsync(), failures);
            await DrainAsync(() => _authentication.CloseAsync(), failures);
            _lifetime.Dispose();

            if (failures.Count != 0)
            {
                throw new AggregateException("Player account shutdown failed.", failures);
            }
        }

        private static async Task DrainAsync(Func<Task> close, List<Exception> failures)
        {
            try
            {
                Task pending = close();
                if (pending != null)
                {
                    await pending;
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }
    }
}
