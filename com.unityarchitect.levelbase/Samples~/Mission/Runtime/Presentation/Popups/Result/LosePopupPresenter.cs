using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using Game.Gameplay;

namespace Game.Mission
{
    /// <summary>
    /// Presents a lost level and offers a new attempt or the way back. Runs on the Unity main thread for the
    /// lifetime of its popup.
    /// </summary>
    public sealed class LosePopupPresenter : Presenter<LosePopupView>
    {
        private readonly ResultPopupNavigationTarget _navigationTarget;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly IGameplayLevels _levels;
        private readonly ILogService _logging;
        private MissionResult? _currentResult;
        private bool _observing;
        private bool _requestActive;

        internal LosePopupPresenter(
            LosePopupView view,
            ResultPopupNavigationTarget navigationTarget,
            ILocalizationService localization,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            IGameplayLevels levels,
            ILogService logging)
            : base(view)
        {
            _navigationTarget = navigationTarget ?? throw new ArgumentNullException(nameof(navigationTarget));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _routeNavigator = routeNavigator ?? throw new ArgumentNullException(nameof(routeNavigator));
            _returnRoute = returnRoute ?? throw new ArgumentNullException(nameof(returnRoute));
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _logging = logging?.For<LosePopupPresenter>() ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            RefreshControls();
        }

        protected override void OnActivate()
        {
            _observing = true;
            View.RetryRequested += OnRetryRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            _navigationTarget.ResultPrepared += OnResultPrepared;
            RefreshControls();
            if (_navigationTarget.TryGetCurrentResult(out MissionResult result))
            {
                SetResult(result);
            }
        }

        protected override void OnDeactivate()
        {
            Unsubscribe();
        }

        protected override void OnDispose()
        {
            Unsubscribe();
        }

        private void OnResultPrepared(MissionResult result)
        {
            if (_observing)
            {
                SetResult(result);
            }
        }

        private void OnLocaleChanged(string locale)
        {
            if (_currentResult.HasValue)
            {
                Render(_currentResult.Value);
            }
        }

        private void SetResult(MissionResult result)
        {
            result.Validate();
            _currentResult = result;
            Render(result);
        }

        private void Render(MissionResult result)
        {
            MissionSnapshot snapshot = result.Snapshot;
            View.SetTitleText(_localization.Get("ui.gameplay.result.failure"));
            View.SetSummaryText(
                _localization.Format(
                    "ui.gameplay.result.summary",
                    snapshot.CollectedEnergy,
                    snapshot.TargetEnergy,
                    (int)Math.Ceiling(snapshot.RemainingSeconds),
                    (int)Math.Ceiling(result.BestRemainingSeconds)));
        }

        private async void OnRetryRequested()
        {
            await RunAsync(
                "Retrying the level from the lose popup failed.",
                async token =>
                {
                    await _popups.DismissAllAsync(true, token);
                    await _levels.RetryAsync();
                });
        }

        private async void OnReturnToMenuRequested()
        {
            await RunAsync(
                "Returning to menu from the lose popup failed.",
                async token =>
                {
                    await _popups.DismissAllAsync(true, token);
                    await _routeNavigator.NavigateAsync(_returnRoute, token);
                });
        }

        private async Task RunAsync(
            string failureMessage, Func<CancellationToken, Task> command)
        {
            if (!_observing || _requestActive)
            {
                return;
            }

            _requestActive = true;
            CancellationToken token = LifetimeToken;
            try
            {
                RefreshControls();
                await command(token);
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
                _requestActive = false;
                RefreshControls();
            }
        }

        private void RefreshControls()
        {
            if (IsDisposed)
            {
                return;
            }

            View.SetRetryBusy(_requestActive);
            View.SetRetryInteractable(!_requestActive);
            View.SetReturnToMenuBusy(_requestActive);
            View.SetReturnToMenuInteractable(!_requestActive);
        }

        private void Unsubscribe()
        {
            _observing = false;
            View.RetryRequested -= OnRetryRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _navigationTarget.ResultPrepared -= OnResultPrepared;
            _currentResult = null;
        }
    }
}
