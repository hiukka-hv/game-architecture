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
        private readonly MissionResultRepository _results;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly ILogService _logging;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        internal ResultPopupPresenter(
            ResultPopupView view,
            MissionResultRepository results,
            ILocalizationService localization,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            ILogService logging)
            : base(view)
        {
            _results = results
                ?? throw new ArgumentNullException(nameof(results));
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
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            Render();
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
            Render();
        }

        private void Render()
        {
            MissionSnapshot? latest = _results.Latest;
            if (!latest.HasValue)
            {
                throw new InvalidOperationException(
                    "The result popup requires a recorded mission result.");
            }

            MissionSnapshot snapshot = latest.Value;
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
                    (int)Math.Ceiling(_results.BestRemainingSeconds)));
        }

        private void Unsubscribe()
        {
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
        }
    }
}
