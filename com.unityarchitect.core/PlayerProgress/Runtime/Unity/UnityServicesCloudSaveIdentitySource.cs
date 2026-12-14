using System;
using Unity.Services.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>
    /// Borrows the initialized UGS authentication service. The initialization owner supplies its exact project
    /// and environment IDs; this adapter never initializes, signs in, signs out, or changes SDK profiles.
    /// </summary>
    internal sealed class UnityServicesCloudSaveIdentitySource : UnityCloudSaveSessionOwner.IIdentitySource, IDisposable
    {
        private readonly IAuthenticationService _authentication;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly string _projectId;
        private readonly string _environmentId;
        private bool _isDisposed;

        internal UnityServicesCloudSaveIdentitySource(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId)
        {
            _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            RequireMainThread();
            // Validate caller-owned routing context before attaching event handlers.
            UnityCloudSaveSessionOwner.Identity context = new UnityCloudSaveSessionOwner.Identity(
                projectId, environmentId, "validation", "validation");
            _projectId = context.ProjectId;
            _environmentId = context.EnvironmentId;
            _authentication.SignedIn += OnInvalidated;
            _authentication.SignedOut += OnInvalidated;
            _authentication.Expired += OnInvalidated;
            _authentication.PlayerIdChanged += OnPlayerChanged;
        }

        public event Action Invalidated;

        public UnityCloudSaveSessionOwner.Identity Capture()
        {
            RequireMainThread();
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(UnityServicesCloudSaveIdentitySource));
            }
            // PlayerId and session tokens can survive sign-out. Neither is evidence of current authorization.
            if (!_authentication.IsSignedIn || !_authentication.IsAuthorized || _authentication.IsExpired ||
                string.IsNullOrWhiteSpace(_authentication.AccessToken) ||
                string.IsNullOrWhiteSpace(_authentication.PlayerId))
            {
                return null;
            }
            return new UnityCloudSaveSessionOwner.Identity(_projectId, _environmentId,
                _authentication.PlayerId, _authentication.AccessToken);
        }

        public void Dispose()
        {
            RequireMainThread();
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            _authentication.SignedIn -= OnInvalidated;
            _authentication.SignedOut -= OnInvalidated;
            _authentication.Expired -= OnInvalidated;
            _authentication.PlayerIdChanged -= OnPlayerChanged;
            OnInvalidated();
            Invalidated = null;
        }

        private void OnPlayerChanged(string subject)
        {
            OnInvalidated();
        }

        private void OnInvalidated()
        {
            Invalidated?.Invoke();
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Authentication SDK access requires the Unity main thread.");
            }
        }
    }
}
