using System;
using System.Threading;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    public sealed class ResultPopupPresenter : Presenter<ResultPopupView>
    {
        private readonly ResultPopupNavigationTarget _navigationTarget;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly ILogService _logging;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private MissionResult? _currentResult;

        internal ResultPopupPresenter(
            ResultPopupView view,
            ResultPopupNavigationTarget navigationTarget,
            ILocalizationService localization,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            ILogService logging)
            : base(view)
        {
            _navigationTarget = navigationTarget
                ?? throw new ArgumentNullException(nameof(navigationTarget));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _returnRoute = returnRoute
                ?? throw new ArgumentNullException(nameof(returnRoute));
            _logging = logging
                ?.For<ResultPopupPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
        }

        protected override void OnActivate()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            _navigationTarget.ResultPrepared += OnResultPrepared;

            if (_navigationTarget.TryGetCurrentResult(
                    out MissionResult result))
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
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
        }

        private async void OnReturnToMenuRequested()
        {
            try
            {
                View.SetReturnToMenuBusy(true);
                View.SetReturnToMenuInteractable(false);
                await _popups.DismissAllAsync(
                    true,
                    _lifetimeSource.Token);
                await _routeNavigator.NavigateAsync(
                    _returnRoute,
                    _lifetimeSource.Token);
            }
            catch (OperationCanceledException)
                when (_lifetimeSource.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Returning to menu from the result popup failed.",
                    exception);
            }
            finally
            {
                if (!IsDisposed)
                {
                    View.SetReturnToMenuBusy(false);
                    if (IsActive)
                    {
                        View.SetReturnToMenuInteractable(true);
                    }
                }
            }
        }

        private void OnLocaleChanged(string locale)
        {
            if (_currentResult.HasValue)
            {
                Render(_currentResult.Value);
            }
        }

        private void OnResultPrepared(MissionResult result)
        {
            SetResult(result);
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
            string titleKey = snapshot.IsSuccessful
                ? "ui.gameplay.result.success"
                : "ui.gameplay.result.failure";
            View.SetTitleText(_localization.Get(titleKey));
            View.SetSummaryText(
                _localization.Format(
                    "ui.gameplay.result.summary",
                    snapshot.CollectedEnergy,
                    snapshot.TargetEnergy,
                    (int)Math.Ceiling(snapshot.RemainingSeconds),
                    (int)Math.Ceiling(result.BestRemainingSeconds)));
        }

        private void Unsubscribe()
        {
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _navigationTarget.ResultPrepared -= OnResultPrepared;
            _currentResult = null;
        }
    }
}
