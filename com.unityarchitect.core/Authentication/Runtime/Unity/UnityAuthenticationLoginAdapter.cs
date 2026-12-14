using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>Owns a neutral login and the chosen Unity credential exchange until both settle.</summary>
    public sealed class UnityAuthenticationLoginAdapter : IUnityAuthenticationSignInProvider
    {
        private readonly IPlayerLoginProvider _login;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly Func<IAuthenticationService, PlayerLoginCredential, Task> _exchange;
        private CancellationTokenSource _cancellation;
        private Task _operation;
        private Task _close;
        private bool _isRunning;
        private bool _isClosing;
        private bool _requiresRecovery;

        public UnityAuthenticationLoginAdapter(IPlayerLoginProvider login, IMainThreadDispatcher dispatcher,
            Func<IAuthenticationService, PlayerLoginCredential, Task> exchange)
        {
            _login = login ?? throw new ArgumentNullException(nameof(login));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _exchange = exchange ?? throw new ArgumentNullException(nameof(exchange));
            RequireMainThread();
        }

        public string Id => _login.Id;
        public bool HasPendingWork => _isRunning || _login.HasPendingWork;
        public bool RequiresRecovery => _requiresRecovery || _login.RequiresRecovery;

        public Task SignInAsync(IAuthenticationService authentication, CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (authentication == null)
            {
                throw new ArgumentNullException(nameof(authentication));
            }
            if (_isClosing || HasPendingWork || RequiresRecovery)
            {
                throw new InvalidOperationException("The login adapter must be open, idle and settled.");
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            _isRunning = true;
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _operation = completion.Task;
            _ = ExecuteAndCompleteAsync(authentication, _cancellation.Token, completion);
            return completion.Task;
        }

        public Task SignOutAsync()
        {
            RequireMainThread();
            if (_isClosing || HasPendingWork || RequiresRecovery)
            {
                throw new InvalidOperationException("Cannot sign out an unsettled login adapter.");
            }
            return _login.SignOutAsync();
        }

        public Task CloseAsync()
        {
            RequireMainThread();
            if (_close == null)
            {
                _isClosing = true;
                _cancellation?.Cancel();
                _close = CloseCoreAsync();
            }
            return _close;
        }

        private async Task ExecuteAndCompleteAsync(IAuthenticationService authentication, CancellationToken token,
            TaskCompletionSource<bool> completion)
        {
            try
            {
                await ExecuteAsync(authentication, token).ConfigureAwait(false);
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException)
            {
                completion.TrySetCanceled();
            }
            catch (Exception)
            {
                completion.TrySetException(new InvalidOperationException("The login exchange failed."));
            }
        }

        private async Task ExecuteAsync(IAuthenticationService authentication, CancellationToken token)
        {
            try
            {
                using (PlayerLoginCredential credential = await _login.SignInAsync(token).ConfigureAwait(false))
                {
                    Task exchange = await _dispatcher.InvokeAsync(() =>
                    {
                        token.ThrowIfCancellationRequested();
                        if (credential == null || credential.ProviderId != Id)
                        {
                            throw new InvalidOperationException("The login returned a different provider credential.");
                        }
                        return _exchange(authentication, credential);
                    }).ConfigureAwait(false);
                    await exchange.ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                }
            }
            catch (OperationCanceledException)
            {
                throw new OperationCanceledException("The settled login exchange was canceled.");
            }
            catch (Exception)
            {
                throw new InvalidOperationException("The login exchange failed.");
            }
            finally
            {
                try
                {
                    await _dispatcher.InvokeAsync(() =>
                    {
                        _isRunning = false;
                        _cancellation.Dispose();
                        _cancellation = null;
                    }).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    _requiresRecovery = true;
                }
            }
        }

        private async Task CloseCoreAsync()
        {
            if (_operation != null)
            {
                try
                {
                    await _operation.ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Failure of a settled exchange does not prevent owned login cleanup.
                }
            }
            Task close = await _dispatcher.InvokeAsync(() => _login.CloseAsync()).ConfigureAwait(false);
            await close.ConfigureAwait(false);
            if (_requiresRecovery)
            {
                throw new InvalidOperationException("Login adapter cleanup requires recovery.");
            }
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Login adapter commands require the owning thread.");
            }
        }
    }
}
