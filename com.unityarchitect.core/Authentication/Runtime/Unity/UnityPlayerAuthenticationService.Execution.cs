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
    public sealed partial class UnityPlayerAuthenticationService
    {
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
                        if (IsUnrecoverableSessionFailure(exception))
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
            NotifySessionChanged();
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

        private static bool IsUnrecoverableSessionFailure(Exception exception)
        {
            return exception is RequestFailedException failure &&
                (failure.ErrorCode == AuthenticationErrorCodes.InvalidSessionToken ||
                 failure.ErrorCode == AuthenticationErrorCodes.ClientNoActiveSession ||
                 failure.ErrorCode == AuthenticationErrorCodes.BannedUser ||
                 failure.ErrorCode == AuthenticationErrorCodes.EnvironmentMismatch);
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
    }
}
