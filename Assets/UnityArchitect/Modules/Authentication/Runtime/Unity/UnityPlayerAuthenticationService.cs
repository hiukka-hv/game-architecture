using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityArchitect.Core.Async;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>
    /// Exclusive command owner for a borrowed initialized UGS SDK. Owns supplied adapters after validation.
    /// Composition must drain cloud/progress consumers before requesting an identity change.
    /// </summary>
    public sealed partial class UnityPlayerAuthenticationService : IPlayerAuthenticationService,
        IPlayerAuthenticationSessionRestorer,
        IPlayerAuthenticationSessionObserver
    {
        private const int MaximumRouteIdLength = 128;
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

        public event Action SessionChanged;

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

        private void Invalidate()
        {
            _session = null;
            NotifySessionChanged();
        }

        private void NotifySessionChanged()
        {
            if (_dispatcher.IsMainThread)
            {
                SafeEventInvoker.InvokeSafely(SessionChanged, null);
                return;
            }

            _dispatcher.Post(() => SafeEventInvoker.InvokeSafely(SessionChanged, null));
        }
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
            if (string.IsNullOrEmpty(value) || value.Length > MaximumRouteIdLength)
            {
                throw new ArgumentException("An exact bounded UGS context ID is required.", parameter);
            }
            foreach (char character in value)
            {
                bool isAsciiAlphanumeric = char.IsLetterOrDigit(character) && character <= 127;
                if (!isAsciiAlphanumeric && character != '-' && character != '_')
                {
                    throw new ArgumentException("UGS context IDs must be route-safe.", parameter);
                }
            }
        }
    }
}
