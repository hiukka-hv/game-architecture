using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    public sealed class PausePopupPresenter : Presenter<PausePopupView>
    {
        private readonly MissionSessionFactory _missionSessions;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly ILogService _logging;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private bool _ownsPause;

        internal PausePopupPresenter(
            PausePopupView view,
            MissionSessionFactory missionSessions,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            ILogService logging)
            : base(view)
        {
            _missionSessions = missionSessions
                ?? throw new ArgumentNullException(nameof(missionSessions));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _returnRoute = returnRoute
                ?? throw new ArgumentNullException(nameof(returnRoute));
            _logging = logging
                ?.For<PausePopupPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetResumeBusy(false);
            View.SetReturnToMenuBusy(false);
            View.SetControlsInteractable(true);
        }

        protected override void OnActivate()
        {
            View.SetResumeBusy(false);
            View.SetReturnToMenuBusy(false);
            View.SetControlsInteractable(true);

            if (!_missionSessions.TrySetPaused(true))
            {
                throw new InvalidOperationException(
                    "The pause popup requires an active mission session.");
            }

            _ownsPause = true;
            View.ResumeRequested += OnResumeRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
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
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
        }

        private async void OnResumeRequested()
        {
            await RunAsync(
                true,
                token => _popups.DismissAsync(token),
                "Resuming the mission failed.");
        }

        private async void OnReturnToMenuRequested()
        {
            await RunAsync(
                false,
                async token =>
                {
                    await _popups.DismissAllAsync(true, token);
                    await _routeNavigator.NavigateAsync(_returnRoute, token);
                    return true;
                },
                "Returning to menu from the pause popup failed.");
        }

        private async Task RunAsync(
            bool isResume,
            Func<CancellationToken, Task<bool>> operation,
            string failureMessage)
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetControlsInteractable(false);
                    if (isResume)
                    {
                        View.SetResumeBusy(true);
                    }
                    else
                    {
                        View.SetReturnToMenuBusy(true);
                    }

                    if (!await operation(_lifetimeSource.Token))
                    {
                        throw new InvalidOperationException(
                            "The pause popup is not active.");
                    }
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(failureMessage, exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        View.SetResumeBusy(false);
                        View.SetReturnToMenuBusy(false);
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
            View.ResumeRequested -= OnResumeRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
        }

        private void ReleasePause()
        {
            if (_ownsPause)
            {
                _missionSessions.TrySetPaused(false);
                _ownsPause = false;
            }
        }
    }
}
