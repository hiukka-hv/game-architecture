using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>One selected cloud lifetime. Progress operations drain before any account change.</summary>
    public sealed class PlayerCloudRuntime : IPlayerAuthenticationService, IPlayerProgressCloudSession,
        IPlayerProgressCloudWriter, IPlayerAuthenticationSessionRestorer
    {
        private readonly IPlayerAuthenticationService _authentication;
        private readonly Func<Task> _initialize;
        private readonly Func<string> _unavailableReason;
        private readonly Func<PlayerAuthenticationSession, IPlayerProgressCloudSession> _createProgress;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private IPlayerProgressCloudSession _progress;
        private Task _startup;
        private Task<PlayerAuthenticationResult> _command;
        private Task _progressClose;
        private Task _readDrain;
        private Task _close;
        private bool _isClosing;
        private bool _readsStopped;
        private bool _requiresRecovery;

        public PlayerCloudRuntime(string cloudId, IPlayerAuthenticationService authentication,
            Func<Task> initialize, Func<string> unavailableReason,
            Func<PlayerAuthenticationSession, IPlayerProgressCloudSession> createProgress,
            IMainThreadDispatcher dispatcher)
        {
            GameLoginProviderCatalog.ValidateId(cloudId, "Cloud ID");
            CloudId = cloudId;
            _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _initialize = initialize ?? throw new ArgumentNullException(nameof(initialize));
            _unavailableReason = unavailableReason ?? throw new ArgumentNullException(nameof(unavailableReason));
            _createProgress = createProgress ?? throw new ArgumentNullException(nameof(createProgress));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            RequireMainThread();
        }

        public string CloudId { get; }
        public string UnavailableReason => _unavailableReason();
        public IReadOnlyList<string> ProviderIds => _authentication.ProviderIds;
        public bool IsBusy => _startup != null && !_startup.IsCompleted ||
            _command != null && !_command.IsCompleted || _authentication.IsBusy;
        public bool RequiresRecovery => _requiresRecovery || _authentication.RequiresRecovery;
        public PlayerAuthenticationSession CurrentSession =>
            _isClosing || IsBusy || RequiresRecovery ? null : _authentication.CurrentSession;

        public Task InitializeAsync()
        {
            RequireMainThread();
            return _isClosing ? Task.CompletedTask : _startup ?? (_startup = _initialize());
        }

        public Task<PlayerAuthenticationResult> SignInAsync(string providerId,
            CancellationToken cancellationToken = default)
            => ChangeAccountAsync(providerId, false, cancellationToken);

        public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken = default)
            => ChangeAccountAsync(null, true, cancellationToken);

        public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken cancellationToken = default)
            => ChangeAccountAsync(null, false, cancellationToken, true);

        public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
        {
            RequireMainThread();
            operation = null;
            PlayerAuthenticationSession session = CurrentSession;
            if (_readsStopped || session == null)
            {
                return false;
            }
            if (_progress == null)
            {
                _progress = _createProgress(session) ?? throw new InvalidOperationException("Cloud reader is missing.");
                _progressClose = null;
            }
            return _progress.TryCapture(out operation);
        }

        public bool TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation)
        {
            RequireMainThread();
            operation = null;
            PlayerAuthenticationSession session = CurrentSession;
            if (_readsStopped || session == null)
            {
                return false;
            }
            if (_progress == null)
            {
                _progress = _createProgress(session);
                _progressClose = null;
            }
            return _progress is IPlayerProgressCloudWriter writer && writer.TryCaptureWrite(out operation);
        }

        public Task StopAndDrainAsync()
        {
            RequireMainThread();
            _readsStopped = true;
            return _readDrain ?? (_readDrain = _progress?.StopAndDrainAsync() ?? Task.CompletedTask);
        }

        public void Resume()
        {
            RequireMainThread();
            if (_isClosing || !_readsStopped || IsBusy || RequiresRecovery || _readDrain == null ||
                !_readDrain.IsCompleted || _readDrain.IsFaulted || _readDrain.IsCanceled)
            {
                throw new InvalidOperationException("Cloud reads can resume only after a successful drain.");
            }
            _progress?.Resume();
            _readDrain = null;
            _readsStopped = false;
        }

        public Task CloseAsync()
        {
            RequireMainThread();
            if (_close == null)
            {
                _isClosing = true;
                _lifetime.Cancel();
                _close = CloseCoreAsync();
            }
            return _close;
        }

        public static PlayerCloudRuntime CreateLocalOnly(IMainThreadDispatcher dispatcher) =>
            new PlayerCloudRuntime("local", new LocalOnlyAuthentication(), () => Task.CompletedTask,
                () => "No cloud is selected.", session => throw new InvalidOperationException("No cloud is selected."),
                dispatcher);

        private Task<PlayerAuthenticationResult> ChangeAccountAsync(string providerId, bool isSignOut,
            CancellationToken token, bool isRestore = false)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = _isClosing ? PlayerAuthenticationOutcome.Closed :
                RequiresRecovery ? PlayerAuthenticationOutcome.RecoveryRequired :
                IsBusy ? PlayerAuthenticationOutcome.Busy :
                token.IsCancellationRequested ? PlayerAuthenticationOutcome.Canceled
                    : (PlayerAuthenticationOutcome?)null;
            if (rejection.HasValue)
            {
                return Task.FromResult(new PlayerAuthenticationResult(rejection.Value));
            }
            if (!isSignOut && _authentication.CurrentSession != null)
            {
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.RequiresSignOut));
            }
            if (!isSignOut && !isRestore)
            {
                bool isRegistered = false;
                foreach (string id in ProviderIds)
                {
                    isRegistered |= id == providerId;
                }
                if (!isRegistered)
                {
                    return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Failed));
                }
            }
            TaskCompletionSource<PlayerAuthenticationResult> completion
                = new TaskCompletionSource<PlayerAuthenticationResult>();
            _command = completion.Task;
            _ = ExecuteChangeAsync(providerId, isSignOut, isRestore, token, completion);
            return _command;
        }

        private async Task ExecuteChangeAsync(string providerId, bool isSignOut, bool isRestore, CancellationToken token,
            TaskCompletionSource<PlayerAuthenticationResult> completion)
        {
            PlayerAuthenticationResult result;
            using (CancellationTokenSource attempt
                = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token))
            {
                try
                {
                    await CloseProgressAsync();
                    attempt.Token.ThrowIfCancellationRequested();
                    if (isRestore)
                    {
                        result = _authentication is IPlayerAuthenticationSessionRestorer restorer
                            ? await restorer.RestoreSessionAsync(attempt.Token)
                            : new PlayerAuthenticationResult(PlayerAuthenticationOutcome.NoSavedSession);
                    }
                    else
                    {
                        result = isSignOut ? await _authentication.SignOutAsync(attempt.Token) :
                            await _authentication.SignInAsync(providerId, attempt.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    result = new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Canceled);
                }
                catch (Exception)
                {
                    _requiresRecovery = true;
                    result = new PlayerAuthenticationResult(PlayerAuthenticationOutcome.RecoveryRequired);
                }
            }
            _readsStopped = _isClosing || _requiresRecovery;
            completion.TrySetResult(result);
        }

        private Task CloseProgressAsync()
        {
            _readsStopped = true;
            return _progressClose ?? (_progressClose = CloseProgressCoreAsync());
        }

        private async Task CloseProgressCoreAsync()
        {
            if (_progress != null)
            {
                await _progress.CloseAsync();
                _progress = null;
            }
            _readDrain = null;
        }

        private async Task CloseCoreAsync()
        {
            if (_startup != null)
            {
                await _startup;
            }
            await CloseProgressAsync();
            Task authenticationClose = _authentication.CloseAsync();
            if (_command != null)
            {
                await _command;
            }
            await authenticationClose;
            _lifetime.Dispose();
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Cloud lifecycle commands require the owning thread.");
            }
        }

        private sealed class LocalOnlyAuthentication : IPlayerAuthenticationService
        {
            public IReadOnlyList<string> ProviderIds => Array.Empty<string>();
            public PlayerAuthenticationSession CurrentSession => null;
            public bool IsBusy => false;
            public bool RequiresRecovery => false;
            public Task<PlayerAuthenticationResult> SignInAsync(string providerId, CancellationToken cancellationToken)
                => Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Failed));
            public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken)
                => Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedOut));
            public Task CloseAsync() => Task.CompletedTask;
        }
    }
}
