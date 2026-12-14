using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.Core;
using UnityEngine;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>Owns UPA browser callbacks and returns credentials; it never calls a cloud authority.</summary>
    public sealed class UnityPlayerAccountsLoginProvider : IPlayerLoginProvider
    {
        private readonly IPlayerAccountService _accounts;
        private readonly IMainThreadDispatcher _dispatcher;
        private volatile Attempt _attempt;
        private volatile bool _requiresRecovery;
        private bool _isClosing;
        private Task _closeTask;

        public UnityPlayerAccountsLoginProvider(IPlayerAccountService accounts,
            IMainThreadDispatcher dispatcher, string clientId)
        {
            _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            RequireMainThread();
            if (string.IsNullOrWhiteSpace(clientId) || clientId != clientId.Trim() || clientId.Length > 512)
            {
                throw new ArgumentException("Configure a matching Unity Player Accounts Client ID.", nameof(clientId));
            }
        }

        /// <summary>Reads the SDK-owned Resources settings without copying or changing them.</summary>
        public static string GetConfiguredClientId()
        {
            // The installed SDK settings type is internal. Use Unity serialization, not SDK reflection.
            UnityEngine.Object settings = Resources.Load<UnityEngine.Object>("UnityPlayerAccountSettings");
            if (settings == null)
            {
                return string.Empty;
            }
            SerializedSettings snapshot = JsonUtility.FromJson<SerializedSettings>(JsonUtility.ToJson(settings));
            return snapshot?.ClientId?.Trim() ?? string.Empty;
        }

        public string Id => "unity.player.accounts";
        public bool HasPendingWork => _attempt != null;
        public bool RequiresRecovery => _requiresRecovery;

        public Task<PlayerLoginCredential> SignInAsync(CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (_isClosing || HasPendingWork || _requiresRecovery)
            {
                throw new InvalidOperationException("The provider must be open, idle and settled before sign-in.");
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<PlayerLoginCredential>(cancellationToken);
            }
            ClearLocalSession();
            Attempt attempt = new Attempt(cancellationToken);
            _attempt = attempt;
            attempt.SignedIn = () => attempt.Outcome.TrySetResult(true);
            attempt.Failed = failure => attempt.Outcome.TrySetResult(false);
            _accounts.SignedIn += attempt.SignedIn;
            _accounts.SignInFailed += attempt.Failed;
            _ = ExecuteAsync(attempt);
            return attempt.Completion.Task;
        }

        public Task SignOutAsync()
        {
            RequireMainThread();
            if (_isClosing || HasPendingWork || _requiresRecovery)
            {
                throw new InvalidOperationException("Cannot sign out a closed or unsettled provider attempt.");
            }
            ClearLocalSession();
            return Task.CompletedTask;
        }

        public Task CloseAsync()
        {
            RequireMainThread();
            if (_closeTask == null)
            {
                _isClosing = true;
                _attempt?.Cancellation.Cancel();
                _closeTask = CloseCoreAsync(_attempt?.Completion.Task ?? Task.CompletedTask);
            }
            return _closeTask;
        }

        private async Task ExecuteAsync(Attempt attempt)
        {
            Exception failure = null;
            PlayerLoginCredential credential = null;
            bool launchFailed = false;
            try
            {
                attempt.Cancellation.Token.ThrowIfCancellationRequested();
                try
                {
                    // This task may finish before the token-exchange callback. Both must be observed.
                    await _accounts.StartSignInAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    launchFailed = true;
                    if (!attempt.Outcome.Task.IsCompleted)
                    {
                        _requiresRecovery = true;
                    }
                }
                bool isSignedIn = await attempt.Outcome.Task.ConfigureAwait(false);
                await _dispatcher.InvokeAsync(() => _requiresRecovery = false).ConfigureAwait(false);
                attempt.Cancellation.Token.ThrowIfCancellationRequested();
                if (launchFailed || !isSignedIn)
                {
                    throw new InvalidOperationException("Player Accounts sign-in failed.");
                }
                credential = await _dispatcher.InvokeAsync(() =>
                {
                    attempt.Cancellation.Token.ThrowIfCancellationRequested();
                    if (!_accounts.IsSignedIn || string.IsNullOrWhiteSpace(_accounts.AccessToken))
                    {
                        throw new InvalidOperationException("Player Accounts did not provide an authorized session.");
                    }
                    return new PlayerLoginCredential(Id, "access.token", _accounts.AccessToken);
                }).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                failure = new OperationCanceledException("The settled sign-in attempt was canceled.");
            }
            catch (Exception)
            {
                failure = new InvalidOperationException("The sign-in attempt failed.");
            }
            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    _accounts.SignedIn -= attempt.SignedIn;
                    _accounts.SignInFailed -= attempt.Failed;
                    _attempt = null;
                    attempt.Cancellation.Dispose();
                }).ConfigureAwait(false);
            }
            catch (Exception)
            {
                _requiresRecovery = true;
                failure = new InvalidOperationException("Provider callback cleanup requires recovery.");
            }
            if (failure == null)
            {
                attempt.Completion.TrySetResult(credential);
            }
            else
            {
                credential?.Dispose();
                attempt.Completion.TrySetException(failure);
            }
        }

        private async Task CloseCoreAsync(Task pending)
        {
            try
            {
                await pending.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Failed sign-in can still have fully settled; cleanup checks ownership below.
            }
            await _dispatcher.InvokeAsync(() =>
            {
                if (HasPendingWork || _requiresRecovery)
                {
                    throw new InvalidOperationException("Provider cleanup remains unresolved.");
                }
                ClearLocalSession();
            }).ConfigureAwait(false);
        }

        private void ClearLocalSession()
        {
            _accounts.SignOut();
            if (_accounts.IsSignedIn)
            {
                _requiresRecovery = true;
                throw new InvalidOperationException("Player Accounts local sign-out was not confirmed.");
            }
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Player Accounts access requires the Unity main thread.");
            }
        }

        [Serializable]
        private sealed class SerializedSettings
        {
            [SerializeField]
            private string clientId = "";
            internal string ClientId => clientId;
        }

        private sealed class Attempt
        {
            internal Attempt(CancellationToken token)
            {
                Cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            }

            internal CancellationTokenSource Cancellation { get; }
            internal TaskCompletionSource<bool> Outcome { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal TaskCompletionSource<PlayerLoginCredential> Completion { get; } =
                new TaskCompletionSource<PlayerLoginCredential>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal Action SignedIn { get; set; }
            internal Action<RequestFailedException> Failed { get; set; }
        }
    }
}
