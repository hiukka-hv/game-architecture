using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    public sealed class PausePopupPresenter : Presenter<PausePopupView>
    {
        private readonly IGameClock _gameClock;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly IGameplayLevels _levels;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();

        private IGamePauseHandle _pause;
        private bool _observing;
        private int _activationVersion;

        internal PausePopupPresenter(
            PausePopupView view,
            IGameClock gameClock,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            IGameplayLevels levels,
            ILogService logging)
            : base(view)
        {
            _gameClock = gameClock ?? throw new ArgumentNullException(nameof(gameClock));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _returnRoute = returnRoute
                ?? throw new ArgumentNullException(nameof(returnRoute));
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _logging = logging
                ?.For<PausePopupPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetResumeBusy(false);
            View.SetReturnToMenuBusy(false);
            View.SetRetryBusy(false);
            View.SetControlsInteractable(true);
        }

        protected override void OnActivate()
        {
            View.SetResumeBusy(false);
            View.SetReturnToMenuBusy(false);
            View.SetRetryBusy(false);
            View.SetControlsInteractable(true);

            // The game clock pauses the running mode, whichever it is, while the popup is open.
            _pause ??= _gameClock.AcquirePause();
            _observing = true;
            _activationVersion++;
            View.ResumeRequested += OnResumeRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            View.RetryRequested += OnRetryRequested;
        }

        protected override void OnDeactivate()
        {
            Unsubscribe();
            ReleasePause();
        }

        protected override void OnDispose()
        {
            Unsubscribe();
            ReleasePause();
            _interactionGate.Dispose();
        }

        private async void OnResumeRequested()
        {
            await RunAsync(
                View.SetResumeBusy,
                token => _popups.DismissAsync(_popups.CurrentRoute, token),
                "Resuming gameplay failed.");
        }

        private async void OnReturnToMenuRequested()
        {
            await RunAsync(
                View.SetReturnToMenuBusy,
                async token =>
                {
                    await _popups.DismissAllAsync(true, token);
                    await _routeNavigator.NavigateAsync(_returnRoute, token);
                    return true;
                },
                "Returning to menu from the pause popup failed.");
        }

        private async void OnRetryRequested()
        {
            // The pause is released with the popup, so the retried level starts on a running clock.
            await RunAsync(
                View.SetRetryBusy,
                async token =>
                {
                    await _popups.DismissAllAsync(true, token);
                    return await _levels.RetryAsync();
                },
                "Retrying the level from the pause popup failed.");
        }

        private async Task RunAsync(
            Action<bool> setBusy,
            Func<CancellationToken, Task<bool>> operation,
            string failureMessage)
        {
            if (!_observing || !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            int version = _activationVersion;
            CancellationToken token = LifetimeToken;
            using (lease)
            {
                try
                {
                    View.SetControlsInteractable(false);
                    setBusy(true);

                    if (!await operation(token))
                    {
                        throw new InvalidOperationException(
                            "The pause popup is not active.");
                    }
                }
                catch (OperationCanceledException)
                    when (token.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(failureMessage, exception);
                }
                finally
                {
                    if (_observing && version == _activationVersion && !IsDisposed)
                    {
                        View.SetResumeBusy(false);
                        View.SetReturnToMenuBusy(false);
                        View.SetRetryBusy(false);
                        if (IsActive)
                        {
                            View.SetControlsInteractable(true);
                        }
                    }
                }
            }
        }

        private void Unsubscribe()
        {
            _observing = false;
            _activationVersion++;
            View.ResumeRequested -= OnResumeRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            View.RetryRequested -= OnRetryRequested;
        }

        private void ReleasePause()
        {
            IGamePauseHandle pause = _pause;
            _pause = null;
            pause?.Dispose();
        }
    }
}
