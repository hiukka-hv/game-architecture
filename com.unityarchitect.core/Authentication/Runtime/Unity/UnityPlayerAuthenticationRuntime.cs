using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.Internal;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Core.Internal;
using UnityEngine;
using UnityArchitect.Core.Async;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>Retains SDK initialization and command ownership until shutdown really settles.</summary>
    public sealed class UnityPlayerAuthenticationRuntime : IPlayerAuthenticationService,
        IPlayerAuthenticationSessionRestorer,
        IPlayerAuthenticationSessionObserver
    {
        private readonly IHost _host;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly string _projectId;
        private readonly string _environmentName;
        private IPlayerAuthenticationService _service;
        private Task _initialization;
        private Task _close;
        private Task<PlayerAuthenticationResult> _command;
        private bool _isClosing;
        private bool _requiresRecovery;

        public UnityPlayerAuthenticationRuntime(UnityPlayerAuthenticationConfig config,
            IMainThreadDispatcher dispatcher,
            Func<IAuthenticationService,
                IEnumerable<IUnityAuthenticationSignInProvider>> createProviders)
            : this(config, dispatcher, new SdkHost(dispatcher, createProviders))
        {
        }

        public UnityPlayerAuthenticationRuntime(UnityPlayerAuthenticationConfig config,
            IMainThreadDispatcher dispatcher, IHost host)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            RequireMainThread();
            UnavailableReason = config == null ? "Account configuration is missing." : config.GetUnavailableReason();
            _projectId = _host.ProjectId;
            if (string.IsNullOrEmpty(UnavailableReason) && !Guid.TryParse(_projectId, out _))
            {
                UnavailableReason = "Link this Unity project in Project Settings > Services.";
            }
            _environmentName = config?.EnvironmentName;
        }

        public event Action SessionChanged;

        public string UnavailableReason { get; private set; }
        public bool IsReady => !_isClosing && _service != null && string.IsNullOrEmpty(UnavailableReason);
        public bool IsBusy => _initialization != null && !_initialization.IsCompleted ||
            _command != null && !_command.IsCompleted || _service != null && _service.IsBusy;
        public bool RequiresRecovery => _requiresRecovery || _service != null && _service.RequiresRecovery;
        public IReadOnlyList<string> ProviderIds => _service?.ProviderIds ?? Array.Empty<string>();
        public PlayerAuthenticationSession CurrentSession
        {
            get
            {
                RequireMainThread();
                if (!IsReady || IsBusy || RequiresRecovery)
                {
                    return null;
                }
                PlayerAuthenticationSession session = _service.CurrentSession;
                if (session != null && !HasExactContext(session))
                {
                    _requiresRecovery = true;
                    return null;
                }
                return session;
            }
        }

        public Task InitializeAsync()
        {
            RequireMainThread();
            if (_isClosing)
            {
                return Task.CompletedTask;
            }
            return _initialization ?? (_initialization = InitializeCoreAsync());
        }

        public Task<PlayerAuthenticationResult> SignInAsync(string providerId,
            CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(new PlayerAuthenticationResult(rejection.Value));
            }
            _command = SignInCoreAsync(providerId, cancellationToken);
            return _command;
        }

        public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(new PlayerAuthenticationResult(rejection.Value));
            }
            _command = RestoreCoreAsync(cancellationToken);
            return _command;
        }

        private void ForwardSessionChanged() => SafeEventInvoker.InvokeSafely(SessionChanged, null);

        private async Task<PlayerAuthenticationResult> RestoreCoreAsync(CancellationToken token)
        {
            if (!(_service is IPlayerAuthenticationSessionRestorer restorer))
            {
                return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.NoSavedSession);
            }
            return await ValidateResultAsync(await restorer.RestoreSessionAsync(token), token);
        }

        public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken = default)
        {
            RequireMainThread();
            PlayerAuthenticationOutcome? rejection = Admission(cancellationToken);
            if (rejection.HasValue)
            {
                return Task.FromResult(new PlayerAuthenticationResult(rejection.Value));
            }
            _command = _service.SignOutAsync(cancellationToken);
            return _command;
        }

        public Task CloseAsync()
        {
            RequireMainThread();
            if (_close == null)
            {
                _isClosing = true;
                _close = CloseCoreAsync();
            }
            return _close;
        }

        private async Task InitializeCoreAsync()
        {
            if (!string.IsNullOrEmpty(UnavailableReason))
            {
                return;
            }
            try
            {
                if (_host.IsInitializedOrInitializing || _host.ProjectId != _projectId)
                {
                    UnavailableReason = "Unity Services belongs to another owner or project. Restart the session.";
                    return;
                }
                await _host.InitializeAsync(_environmentName);
                RequireMainThread();
                if (_host.ProjectId != _projectId)
                {
                    throw new InvalidOperationException("Unity project changed during initialization.");
                }
                // Construct even during shutdown so any initialized SDK credentials get an owned cleanup.
                _service = _host.CreateService(_projectId);
                if (_service == null)
                {
                    throw new InvalidOperationException("No authentication command owner was created.");
                }

                if (_service is IPlayerAuthenticationSessionObserver observer)
                {
                    observer.SessionChanged += ForwardSessionChanged;
                }
            }
            catch (Exception)
            {
                UnavailableReason =
                    "Account services could not start. Restart the session after checking configuration.";
                _requiresRecovery = true;
            }
        }

        private async Task<PlayerAuthenticationResult> SignInCoreAsync(string providerId, CancellationToken token)
        {
            return await ValidateResultAsync(await _service.SignInAsync(providerId, token), token);
        }

        private async Task<PlayerAuthenticationResult> ValidateResultAsync(PlayerAuthenticationResult result,
            CancellationToken token)
        {
            RequireMainThread();
            if (result.Outcome == PlayerAuthenticationOutcome.SignedIn &&
                (token.IsCancellationRequested || _isClosing || !HasExactContext(result.Session)))
            {
                if (_isClosing)
                {
                    // CloseAsync already owns cancellation and cleanup; never issue a competing sign-out.
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Canceled);
                }
                bool isContextMismatch = !HasExactContext(result.Session);
                PlayerAuthenticationResult cleanup = await _service.SignOutAsync();
                if (isContextMismatch || cleanup.Outcome != PlayerAuthenticationOutcome.SignedOut)
                {
                    _requiresRecovery = true;
                    UnavailableReason = "Account environment does not match this game session. Check configuration.";
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.RecoveryRequired);
                }
                return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Canceled);
            }
            return result;
        }

        private bool HasExactContext(PlayerAuthenticationSession session)
        {
            try
            {
                return session != null && session.Authority == "ugs/" + _projectId &&
                    Guid.TryParse(session.EnvironmentId, out _) && _host.ProjectId == _projectId &&
                    _host.EnvironmentId == session.EnvironmentId;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private PlayerAuthenticationOutcome? Admission(CancellationToken token)
        {
            if (_isClosing)
            {
                return PlayerAuthenticationOutcome.Closed;
            }
            if (token.IsCancellationRequested)
            {
                return PlayerAuthenticationOutcome.Canceled;
            }
            if (IsBusy)
            {
                return PlayerAuthenticationOutcome.Busy;
            }
            if (RequiresRecovery)
            {
                return PlayerAuthenticationOutcome.RecoveryRequired;
            }
            return IsReady ? null : PlayerAuthenticationOutcome.Failed;
        }

        private async Task CloseCoreAsync()
        {
            if (_initialization != null)
            {
                await _initialization;
            }
            // Close also cancels an SDK attempt whose caller has already received CleanupPending.
            Task serviceClose = _service?.CloseAsync() ?? Task.CompletedTask;
            if (_command != null)
            {
                await _command;
            }
            await serviceClose;
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Authentication runtime requires its owning thread.");
            }
        }

        /// <summary>Platform initialization boundary, injectable for controlled lifecycle tests.</summary>
        public interface IHost
        {
            bool IsInitializedOrInitializing { get; }
            string ProjectId { get; }
            string EnvironmentId { get; }
            Task InitializeAsync(string environmentName);
            IPlayerAuthenticationService CreateService(string projectId);
        }

        private sealed class SdkHost : IHost
        {
            private readonly IMainThreadDispatcher _dispatcher;
            private readonly Func<IAuthenticationService,
                IEnumerable<IUnityAuthenticationSignInProvider>> _createProviders;

            internal SdkHost(IMainThreadDispatcher dispatcher,
                Func<IAuthenticationService,
                    IEnumerable<IUnityAuthenticationSignInProvider>> createProviders)
            {
                _dispatcher = dispatcher;
                _createProviders = createProviders ?? throw new ArgumentNullException(nameof(createProviders));
            }

            public bool IsInitializedOrInitializing => UnityServices.State != ServicesInitializationState.Uninitialized;
            public string ProjectId => Application.cloudProjectId;
            // Installed UGS exposes the authenticated environment via this public, version-bound SDK component.
            public string EnvironmentId => CoreRegistry.Instance.GetServiceComponent<IEnvironmentId>().EnvironmentId;
            private string _environmentName;

            public Task InitializeAsync(string environmentName)
            {
                _environmentName = environmentName;
                return UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(environmentName));
            }
            public IPlayerAuthenticationService CreateService(string projectId) =>
                new UnityPlayerAuthenticationService(AuthenticationService.Instance, _dispatcher, projectId,
                    () => EnvironmentId, _createProviders(AuthenticationService.Instance),
                    new UnityAuthenticationSessionStore(projectId, _environmentName,
                        AuthenticationService.Instance.Profile));
        }
    }
}
