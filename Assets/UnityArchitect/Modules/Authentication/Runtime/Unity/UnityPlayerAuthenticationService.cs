using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>
    /// Exclusive command owner for a borrowed initialized UGS SDK. Owns supplied adapters after validation.
    /// Composition must drain cloud/progress consumers before requesting an identity change.
    /// </summary>
    public sealed class UnityPlayerAuthenticationService : IPlayerAuthenticationService,
        IPlayerAuthenticationSessionRestorer
    {
        private readonly IAuthenticationService _authentication;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly Dictionary<string, IUnityAuthenticationSignInProvider> _providers;
        private readonly string _authority;
        private readonly Func<string> _resolveEnvironmentId;
        private readonly ISessionStore _sessionStore;
        private PlayerAuthenticationSession _resumeSession;
        private string _environmentId;
        private volatile PlayerAuthenticationSession _session;
        private volatile Attempt _attempt;
        private volatile bool _requiresRecovery;
        private volatile bool _isClosing;
        private Task _closeTask;

        public UnityPlayerAuthenticationService(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId,
            IEnumerable<IUnityAuthenticationSignInProvider> providers)
            : this(authentication, dispatcher, projectId, FixedEnvironment(environmentId), providers)
        {
        }

        /// <summary>Resolves the SDK environment after sign-in and pins it for this owner's lifetime.</summary>
        public UnityPlayerAuthenticationService(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, Func<string> resolveEnvironmentId,
            IEnumerable<IUnityAuthenticationSignInProvider> providers)
            : this(authentication, dispatcher, projectId, resolveEnvironmentId, providers, null)
        {
        }

        /// <summary>Adds durable non-secret resume context without changing existing constructor contracts.</summary>
        public UnityPlayerAuthenticationService(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, Func<string> resolveEnvironmentId,
            IEnumerable<IUnityAuthenticationSignInProvider> providers, ISessionStore sessionStore)
        {
            _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            RequireMainThread();
            RequireRouteId(projectId, nameof(projectId));
            _resolveEnvironmentId = resolveEnvironmentId ?? throw new ArgumentNullException(nameof(resolveEnvironmentId));
            _authority = "ugs/" + projectId;
            if (providers == null)
            {
                throw new ArgumentNullException(nameof(providers));
            }
            _providers = new Dictionary<string, IUnityAuthenticationSignInProvider>(StringComparer.Ordinal);
            List<string> ids = new List<string>();
            foreach (IUnityAuthenticationSignInProvider provider in providers)
            {
                if (provider == null)
                {
                    throw new ArgumentException("Provider registration must not be null.", nameof(providers));
                }
                string id = provider.Id;
                // Reuse the public identity admission rules without touching a provider's SDK.
                _ = new PlayerAuthenticationSession(_authority, "validation", "validation", id);
                if (_providers.ContainsKey(id) || provider.HasPendingWork || provider.RequiresRecovery)
                {
                    throw new ArgumentException("Providers must be unique, idle and usable.", nameof(providers));
                }
                _providers.Add(id, provider);
                ids.Add(id);
            }
            ProviderIds = ids.AsReadOnly();
            _sessionStore = sessionStore;
            _resumeSession = sessionStore?.Load();
            _authentication.SignedIn += Invalidate;
            _authentication.SignedOut += Invalidate;
            _authentication.Expired += Invalidate;
            _authentication.PlayerIdChanged += OnPlayerChanged;
        }

        public IReadOnlyList<string> ProviderIds { get; }
        public bool IsBusy => _attempt != null;
        public bool RequiresRecovery
        {
            get
            {
                RequireMainThread();
                if (_requiresRecovery)
                {
                    return true;
                }
                foreach (IUnityAuthenticationSignInProvider provider in _providers.Values)
                {
                    if (provider.RequiresRecovery)
                    {
                        return true;
                    }
                }
                return false;
            }
        }
        public PlayerAuthenticationSession CurrentSession
        {
            get
            {
                RequireMainThread();
                if (_isClosing || IsBusy || RequiresRecovery || _session == null)
                {
                    return null;
                }
                if (!IsAuthorized() || _session.SubjectId != _authentication.PlayerId)
                {
                    _session = null;
                }
                if (_session != null && !HasExactEnvironment())
                {
                    _session = null;
                    _requiresRecovery = true;
                }
                return _session;
            }
        }

        public Task<PlayerAuthenticationResult> SignInAsync(string providerId,
            CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            if (providerId == null ||
                !_providers.TryGetValue(providerId, out IUnityAuthenticationSignInProvider provider))
            {
                throw new ArgumentException("Register the selected provider before signing in.", nameof(providerId));
            }
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(Result(rejection.Value));
            }
            if (_authentication.IsSignedIn || _resumeSession != null)
            {
                return Task.FromResult(Result(PlayerAuthenticationOutcome.RequiresSignOut));
            }
            Attempt attempt = Begin(cancellationToken);
            _ = ExecuteSignInAsync(attempt, provider, providerId);
            return WaitForCallerAsync(attempt, cancellationToken);
        }

        public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(Result(rejection.Value));
            }
            if (CurrentSession != null || _authentication.IsSignedIn)
            {
                return Task.FromResult(Result(PlayerAuthenticationOutcome.RequiresSignOut));
            }
            Attempt attempt = Begin(cancellationToken);
            _ = ExecuteRestoreAsync(attempt);
            return WaitForCallerAsync(attempt, cancellationToken);
        }

        private async Task ExecuteRestoreAsync(Attempt attempt)
        {
            PlayerAuthenticationResult result = Result(PlayerAuthenticationOutcome.RestoreUnavailable);
            try
            {
                PlayerAuthenticationSession saved = _resumeSession;
                if (saved == null || !_authentication.SessionTokenExists)
                {
                    ClearResume();
                    result = Result(PlayerAuthenticationOutcome.NoSavedSession);
                }
                else if (saved.Authority != _authority || !_providers.ContainsKey(saved.ProviderId))
                {
                    ClearResume();
                    result = Result(PlayerAuthenticationOutcome.SessionExpired);
                }
                else
                {
                    // The installed SDK uses its cached session token. Never fall back to account creation.
                    await _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false })
                        .ConfigureAwait(false);
                    result = await _dispatcher.InvokeAsync(() =>
                    {
                        bool matches = IsAuthorized() && _authentication.PlayerId == saved.SubjectId &&
                            _resolveEnvironmentId() == saved.EnvironmentId;
                        if (!matches)
                        {
                            ClearResume();
                            return Result(PlayerAuthenticationOutcome.SessionExpired);
                        }
                        _environmentId = saved.EnvironmentId;
                        if (attempt.Cancellation.IsCancellationRequested || _isClosing)
                        {
                            _authentication.SignOut(false);
                            return Result(PlayerAuthenticationOutcome.Canceled);
                        }
                        return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn, saved);
                    }).ConfigureAwait(false);
                }
            }
            catch (Exception exception)
            {
                try
                {
                    result = await _dispatcher.InvokeAsync(() =>
                    {
                        _session = null;
                        bool invalid = exception is RequestFailedException failure &&
                            (failure.ErrorCode == AuthenticationErrorCodes.InvalidSessionToken ||
                             failure.ErrorCode == AuthenticationErrorCodes.ClientNoActiveSession ||
                             failure.ErrorCode == AuthenticationErrorCodes.BannedUser ||
                             failure.ErrorCode == AuthenticationErrorCodes.EnvironmentMismatch);
                        if (invalid)
                        {
                            ClearResume();
                            return Result(PlayerAuthenticationOutcome.SessionExpired);
                        }
                        _authentication.SignOut(false);
                        return Result(attempt.Cancellation.IsCancellationRequested || _isClosing
                            ? PlayerAuthenticationOutcome.Canceled : PlayerAuthenticationOutcome.RestoreUnavailable);
                    }).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    _requiresRecovery = true;
                    result = Result(PlayerAuthenticationOutcome.RecoveryRequired);
                }
            }
            await FinishAsync(attempt, result).ConfigureAwait(false);
        }

        private void ClearResume()
        {
            _resumeSession = null;
            // Clear SDK first: even a failed metadata deletion must not leave usable credentials.
            _authentication.SignOut(true);
            _sessionStore?.Clear();
            if (_authentication.IsSignedIn || _authentication.SessionTokenExists)
            {
                throw new InvalidOperationException("Saved authentication could not be cleared.");
            }
        }

        public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(Result(rejection.Value));
            }
            Attempt attempt = Begin(cancellationToken);
            _ = ExecuteSignOutAsync(attempt);
            return WaitForCallerAsync(attempt, cancellationToken);
        }

        public Task CloseAsync()
        {
            RequireMainThread();
            if (_closeTask == null)
            {
                _isClosing = true;
                _session = null;
                _attempt?.Cancellation.Cancel();
                _closeTask = CloseCoreAsync(_attempt?.Completion.Task ?? Task.FromResult(
                    Result(PlayerAuthenticationOutcome.SignedOut)));
            }
            return _closeTask;
        }

        private Attempt Begin(CancellationToken token)
        {
            _session = null;
            Attempt attempt = new Attempt(token);
            _attempt = attempt;
            return attempt;
        }

        private PlayerAuthenticationOutcome? Admission(CancellationToken token)
        {
            if (_isClosing)
            {
                return PlayerAuthenticationOutcome.Closed;
            }
            if (RequiresRecovery)
            {
                return PlayerAuthenticationOutcome.RecoveryRequired;
            }
            if (IsBusy)
            {
                return _attempt.Cancellation.IsCancellationRequested ? PlayerAuthenticationOutcome.CleanupPending :
                    PlayerAuthenticationOutcome.Busy;
            }
            if (token.IsCancellationRequested)
            {
                return PlayerAuthenticationOutcome.Canceled;
            }
            return null;
        }

        private async Task ExecuteSignInAsync(Attempt attempt,
            IUnityAuthenticationSignInProvider provider, string providerId)
        {
            PlayerAuthenticationResult result = Result(PlayerAuthenticationOutcome.Failed);
            bool isSuccessful = false;
            try
            {
                await provider.SignInAsync(_authentication, attempt.Cancellation.Token).ConfigureAwait(false);
                result = await _dispatcher.InvokeAsync(() =>
                {
                    if (provider.HasPendingWork || provider.RequiresRecovery)
                    {
                        _requiresRecovery = true;
                        return Result(PlayerAuthenticationOutcome.RecoveryRequired);
                    }
                    if (attempt.Cancellation.IsCancellationRequested || _isClosing)
                    {
                        return Result(PlayerAuthenticationOutcome.Canceled);
                    }
                    if (!IsAuthorized())
                    {
                        return Result(PlayerAuthenticationOutcome.Failed);
                    }
                    string environmentId = _resolveEnvironmentId();
                    RequireRouteId(environmentId, nameof(environmentId));
                    if (_environmentId != null && _environmentId != environmentId)
                    {
                        return Result(PlayerAuthenticationOutcome.Failed);
                    }
                    _environmentId = environmentId;
                    PlayerAuthenticationSession session = new PlayerAuthenticationSession(_authority, environmentId,
                        _authentication.PlayerId, providerId);
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn, session);
                }).ConfigureAwait(false);
                isSuccessful = result.Outcome == PlayerAuthenticationOutcome.SignedIn;
            }
            catch (Exception)
            {
                // SDK exceptions may contain credentials or private responses. Expose stable outcomes only.
                result = Result(attempt.Cancellation.IsCancellationRequested ? PlayerAuthenticationOutcome.Canceled :
                    PlayerAuthenticationOutcome.Failed);
            }
            try
            {
                if (!isSuccessful && !await CleanupAsync(new[] { provider }).ConfigureAwait(false))
                {
                    result = Result(PlayerAuthenticationOutcome.RecoveryRequired);
                }
            }
            catch (Exception)
            {
                _requiresRecovery = true;
                result = Result(PlayerAuthenticationOutcome.RecoveryRequired);
            }
            await FinishAsync(attempt, result, provider).ConfigureAwait(false);
        }

        private async Task ExecuteSignOutAsync(Attempt attempt)
        {
            PlayerAuthenticationResult result;
            try
            {
                bool isClean = await CleanupAsync(_providers.Values).ConfigureAwait(false);
                result = Result(isClean ? PlayerAuthenticationOutcome.SignedOut :
                    PlayerAuthenticationOutcome.RecoveryRequired);
            }
            catch (Exception)
            {
                _requiresRecovery = true;
                result = Result(PlayerAuthenticationOutcome.RecoveryRequired);
            }
            await FinishAsync(attempt, result).ConfigureAwait(false);
        }

        private async Task<bool> CleanupAsync(IEnumerable<IUnityAuthenticationSignInProvider> providers)
        {
            foreach (IUnityAuthenticationSignInProvider provider in providers)
            {
                bool isPending = await _dispatcher.InvokeAsync(() =>
                    provider.HasPendingWork || provider.RequiresRecovery).ConfigureAwait(false);
                if (isPending)
                {
                    _requiresRecovery = true;
                    return false;
                }
                try
                {
                    Task cleanup = await _dispatcher.InvokeAsync(() => provider.SignOutAsync()).ConfigureAwait(false);
                    await cleanup.ConfigureAwait(false);
                }
                catch (Exception)
                {
                    _requiresRecovery = true;
                }
                if (await _dispatcher.InvokeAsync(() => provider.HasPendingWork).ConfigureAwait(false))
                {
                    _requiresRecovery = true;
                    return false;
                }
            }
            await _dispatcher.InvokeAsync(() =>
            {
                _session = null;
                ClearResume();
                if (_authentication.IsSignedIn || _authentication.SessionTokenExists)
                {
                    _requiresRecovery = true;
                }
            }).ConfigureAwait(false);
            return !_requiresRecovery;
        }

        private async Task FinishAsync(Attempt attempt, PlayerAuthenticationResult result,
            IUnityAuthenticationSignInProvider provider = null)
        {
            try
            {
                if (result.Outcome == PlayerAuthenticationOutcome.SignedIn)
                {
                    bool committed = await _dispatcher.InvokeAsync(() =>
                    {
                        if (attempt.Cancellation.IsCancellationRequested || _isClosing || !IsAuthorized() ||
                            _authentication.PlayerId != result.Session.SubjectId || !HasExactEnvironment())
                        {
                            return false;
                        }
                        // The last authorization check and publication share the owning-thread commit boundary.
                        _sessionStore?.Save(result.Session);
                        _resumeSession = _sessionStore == null ? null : result.Session;
                        _session = result.Session;
                        Complete(attempt, result);
                        return true;
                    }).ConfigureAwait(false);
                    if (committed)
                    {
                        return;
                    }
                    bool isClean;
                    bool canPreserve = await _dispatcher.InvokeAsync(() =>
                        provider == null && _resumeSession != null && !_requiresRecovery &&
                        (attempt.Cancellation.IsCancellationRequested || _isClosing) && HasExactEnvironment() &&
                        _authentication.PlayerId == _resumeSession.SubjectId).ConfigureAwait(false);
                    if (canPreserve)
                    {
                        await _dispatcher.InvokeAsync(() =>
                        {
                            _session = null;
                            _authentication.SignOut(false);
                        }).ConfigureAwait(false);
                        isClean = true;
                    }
                    else
                    {
                        isClean = await CleanupAsync(provider == null ? _providers.Values :
                            (IEnumerable<IUnityAuthenticationSignInProvider>)new[] { provider }).ConfigureAwait(false);
                    }
                    result = Result(!isClean ? PlayerAuthenticationOutcome.RecoveryRequired :
                        attempt.Cancellation.IsCancellationRequested || _isClosing ?
                        PlayerAuthenticationOutcome.Canceled : PlayerAuthenticationOutcome.Failed);
                }
                await _dispatcher.InvokeAsync(() => Complete(attempt, result)).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Keep the attempt owned if the owner thread can no longer finish cleanup.
                _requiresRecovery = true;
                attempt.Completion.TrySetResult(Result(PlayerAuthenticationOutcome.RecoveryRequired));
            }
        }

        private void Complete(Attempt attempt, PlayerAuthenticationResult result)
        {
            _attempt = null;
            attempt.Cancellation.Dispose();
            attempt.Completion.TrySetResult(result);
        }

        private async Task CloseCoreAsync(Task<PlayerAuthenticationResult> pending)
        {
            await pending.ConfigureAwait(false);
            foreach (IUnityAuthenticationSignInProvider provider in _providers.Values)
            {
                Task close = await _dispatcher.InvokeAsync(() => provider.CloseAsync()).ConfigureAwait(false);
                await close.ConfigureAwait(false);
            }
            await _dispatcher.InvokeAsync(() =>
            {
                bool preserve = !_requiresRecovery && _resumeSession != null &&
                    _resumeSession.Authority == _authority && _providers.ContainsKey(_resumeSession.ProviderId) &&
                    _authentication.PlayerId == _resumeSession.SubjectId;
                if (preserve)
                {
                    _authentication.SignOut(false);
                }
                else
                {
                    ClearResume();
                }
                _authentication.SignedIn -= Invalidate;
                _authentication.SignedOut -= Invalidate;
                _authentication.Expired -= Invalidate;
                _authentication.PlayerIdChanged -= OnPlayerChanged;
                if (_authentication.IsSignedIn || !preserve && _authentication.SessionTokenExists || _requiresRecovery)
                {
                    throw new InvalidOperationException("Authentication cleanup requires recovery.");
                }
            }).ConfigureAwait(false);
        }

        private static async Task<PlayerAuthenticationResult> WaitForCallerAsync(
            Attempt attempt, CancellationToken token)
        {
            TaskCompletionSource<bool> canceled = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => canceled.TrySetResult(true)))
            {
                await Task.WhenAny(attempt.Completion.Task, canceled.Task).ConfigureAwait(false);
                if (attempt.Completion.Task.IsCompleted)
                {
                    return await attempt.Completion.Task.ConfigureAwait(false);
                }
                return Result(PlayerAuthenticationOutcome.CleanupPending);
            }
        }

        private bool HasExactEnvironment()
        {
            try
            {
                return _environmentId != null && _environmentId == _resolveEnvironmentId();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static Func<string> FixedEnvironment(string environmentId)
        {
            RequireRouteId(environmentId, nameof(environmentId));
            return () => environmentId;
        }

        private bool IsAuthorized() => _authentication.IsSignedIn && _authentication.IsAuthorized &&
            !_authentication.IsExpired && !string.IsNullOrWhiteSpace(_authentication.PlayerId) &&
            !string.IsNullOrWhiteSpace(_authentication.AccessToken);

        private void Invalidate() => _session = null;
        private void OnPlayerChanged(string subject) => Invalidate();

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Authentication commands require the Unity main thread.");
            }
        }

        private static PlayerAuthenticationResult Result(PlayerAuthenticationOutcome outcome)
            => new PlayerAuthenticationResult(outcome);

        private static void RequireRouteId(string value, string parameter)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 128)
            {
                throw new ArgumentException("An exact bounded UGS context ID is required.", parameter);
            }
            foreach (char character in value)
            {
                if (!char.IsLetterOrDigit(character) || character > 127)
                {
                    if (character != '-' && character != '_')
                    {
                        throw new ArgumentException("UGS context IDs must be route-safe.", parameter);
                    }
                }
            }
        }

        /// <summary>Persisted non-secret context. Implementations must never store access or session tokens.</summary>
        public interface ISessionStore
        {
            PlayerAuthenticationSession Load();
            void Save(PlayerAuthenticationSession session);
            void Clear();
        }

        private sealed class Attempt
        {
            internal Attempt(CancellationToken token)
            {
                Cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            }

            internal CancellationTokenSource Cancellation { get; }
            internal TaskCompletionSource<PlayerAuthenticationResult> Completion { get; } =
                new TaskCompletionSource<PlayerAuthenticationResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
