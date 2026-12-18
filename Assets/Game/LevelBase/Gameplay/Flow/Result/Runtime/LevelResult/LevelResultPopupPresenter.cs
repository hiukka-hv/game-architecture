using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    /// <summary>
    /// Shows a settled <see cref="LevelOutcome"/> and runs the command the player picks: next level, retry, skip or
    /// back to the menu. A won level starts its interstitial before either way out without waiting for it to close,
    /// so an ad whose close callback never arrives cannot hold the player on the finished level. From the configured
    /// level on, next goes back to the menu instead. One command at a time; main thread only, for the lifetime of its
    /// popup.
    /// </summary>
    public sealed class LevelResultPopupPresenter : Presenter<LevelResultPopupView>
    {
        private readonly LevelResultPopupNavigationTarget _target;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _navigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly IGameplayLevels _levels;
        private readonly ILogService _logging;
        private readonly ILevelWinInterstitial _interstitial;
        private readonly int _returnHomeFromLevel;
        private readonly IRewardPresentationService _presentation;
        private readonly ILevelWinDouble _double;
        private RewardReservation _reservation;
        private LevelOutcome _outcome;
        private bool _observing;
        private bool _busy;

        internal LevelResultPopupPresenter(LevelResultPopupView view, LevelResultPopupNavigationTarget target,
            ILocalizationService localization, IUIPopupService popups, IApplicationRouteNavigator navigator,
            ApplicationRoute returnRoute, IGameplayLevels levels, ILogService logging,
            ILevelWinInterstitial interstitial, int returnHomeFromLevel = 0,
            IRewardPresentationService presentation = null, ILevelWinDouble winDouble = null)
            : base(view)
        {
            _double = winDouble;
            _presentation = presentation;
            _returnHomeFromLevel = returnHomeFromLevel;
            _interstitial = interstitial ?? throw new ArgumentNullException(nameof(interstitial));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            _returnRoute = returnRoute ?? throw new ArgumentNullException(nameof(returnRoute));
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _logging = logging?.For<LevelResultPopupPresenter>() ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnActivate()
        {
            _observing = true;
            View.ActionRequested += OnActionRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            View.DoubleRewardRequested += OnDoubleRewardRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            _target.Prepared += Show;
            View.SetActionsBusy(_busy);
            if (_target.Current != null)
            {
                Show(_target.Current);
            }
        }

        protected override void OnDeactivate() => Unsubscribe();

        protected override void OnDispose() => Unsubscribe();

        private void Show(LevelOutcome outcome)
        {
            _outcome = outcome;
            // The win already paid; the popup's counters keep the old number until the player claims it.
            ReleaseReward();
            if (_presentation != null && outcome.Won && outcome.Rewards.Count > 0)
            {
                _reservation = _presentation.Reserve(outcome.Rewards);
            }

            Render();
            View.SetActionVisible(LevelResultAction.Next, outcome.Won && outcome.HasNext);
            View.SetActionVisible(LevelResultAction.Retry, !outcome.Won);
            View.SetActionVisible(LevelResultAction.Skip, !outcome.Won && outcome.CanSkip);
            View.SetReward(RewardAmount(outcome));
            View.SetDoubleRewardVisible(_double != null && _double.IsOffered(outcome));
            View.SetDoubleRewardAmount(RewardAmount(outcome, 2));
        }

        // The first reward's amount: a result popup shows one, typically the coins the win paid.
        internal static string RewardAmount(LevelOutcome outcome, long times = 1) => outcome.Rewards.Count == 0 ? null
            : (outcome.Rewards[0].Amount * times).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private void Render()
        {
            if (_outcome == null)
            {
                return;
            }

            string title = !_outcome.Won ? "ui.gameplay.level.lost"
                : _outcome.HasNext ? "ui.gameplay.level.won" : "ui.gameplay.level.completed";
            View.SetTitleText(_localization.Get(title));
            View.SetSummaryText(_localization.Format("ui.gameplay.level.summary", _outcome.LevelNumber));
        }

        private void OnLocaleChanged(string locale) => Render();

        // From the configured level on, a won level's next button goes home; the progress already moved on.
        private bool ReturnsHome(LevelOutcome outcome) =>
            _returnHomeFromLevel > 0 && outcome != null && outcome.Won && outcome.LevelNumber >= _returnHomeFromLevel;

        private async void OnActionRequested(LevelResultAction action)
        {
            await RunAsync($"The level result action '{action}' failed.", async token =>
            {
                await ClaimRewardAsync(token);
                token.ThrowIfCancellationRequested();
                await _popups.DismissAllAsync(true);
                switch (action)
                {
                    case LevelResultAction.Next:
                        StartInterstitial(_outcome?.LevelNumber ?? 0);
                        if (ReturnsHome(_outcome))
                        {
                            await _navigator.NavigateAsync(_returnRoute);
                        }
                        else
                        {
                            await _levels.NextAsync();
                        }

                        break;
                    case LevelResultAction.Retry:
                        await _levels.RetryAsync();
                        break;
                    default:
                        await _levels.SkipAsync();
                        break;
                }
            });
        }

        private async void OnReturnToMenuRequested()
        {
            await RunAsync("Returning to menu from the level result failed.", async token =>
            {
                await ClaimRewardAsync(token);
                token.ThrowIfCancellationRequested();
                await _popups.DismissAllAsync(true);
                // Going home from a win counts as leaving the win, so its interstitial is due as after next.
                if (_outcome != null && _outcome.Won)
                {
                    StartInterstitial(_outcome.LevelNumber);
                }

                await _navigator.NavigateAsync(_returnRoute);
            });
        }

        // Starts the win interstitial and goes on at once: the next level or the menu loads behind the ad. A full-screen
        // ad may never report its close (the app left and reopened from its icon while it showed), so nothing waits
        // for it. Not bound to the popup's lifetime, which ends with the level; a failure is logged.
        private void StartInterstitial(int levelNumber)
        {
            _ = ShowInterstitialAsync(levelNumber);
        }

        private async Task ShowInterstitialAsync(int levelNumber)
        {
            try
            {
                await _interstitial.ShowAfterWinAsync(levelNumber, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logging.Error("The level win interstitial failed.", exception);
            }
        }

        private async void OnDoubleRewardRequested()
        {
            LevelOutcome outcome = _outcome;
            if (_double == null || outcome == null || !_double.IsOffered(outcome))
            {
                return;
            }

            await RunAsync("Doubling the level win reward failed.", async token =>
            {
                var origin = View.RewardOrigin;
                View.SetActionVisible(LevelResultAction.Next, false);
                View.SetDoubleRewardVisible(false);
                bool claimed = false;
                try
                {
                    claimed = await _double.ClaimAsync(outcome, origin, token);
                    if (claimed && _observing && ReferenceEquals(_outcome, outcome))
                    {
                        token.ThrowIfCancellationRequested();
                        ReleaseReward();
                        await _popups.DismissAllAsync(true);
                        if (outcome.HasNext)
                        {
                            await _levels.NextAsync();
                        }
                        else
                        {
                            await _navigator.NavigateAsync(_returnRoute);
                        }
                    }
                }
                finally
                {
                    if (_observing && !IsDisposed && ReferenceEquals(_outcome, outcome))
                    {
                        View.SetActionVisible(LevelResultAction.Next, outcome.HasNext);
                        View.SetDoubleRewardVisible(!claimed);
                        if (claimed)
                        {
                            View.SetReward(RewardAmount(outcome, 2));
                        }
                    }
                }
            });
        }

        // The paid reward flies from the popup into its counter before the popup closes and any ad shows.
        private async Task ClaimRewardAsync(CancellationToken token)
        {
            RewardReservation reservation = _reservation;
            _reservation = null;
            if (reservation != null && reservation.IsHeld)
            {
                await _presentation.PresentAsync(new RewardPresentationRequest(reservation, View.RewardOrigin), token);
            }
        }

        private void ReleaseReward()
        {
            RewardReservation reservation = _reservation;
            _reservation = null;
            reservation?.Dispose();
        }

        private async Task RunAsync(string failure, Func<CancellationToken, Task> command)
        {
            if (!_observing || _busy)
            {
                return;
            }

            _busy = true;
            CancellationToken token = LifetimeToken;
            try
            {
                View.SetActionsBusy(true);
                await command(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(failure, exception);
            }
            finally
            {
                _busy = false;
                if (!IsDisposed)
                {
                    View.SetActionsBusy(false);
                }
            }
        }

        private void Unsubscribe()
        {
            _observing = false;
            View.ActionRequested -= OnActionRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            View.DoubleRewardRequested -= OnDoubleRewardRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _target.Prepared -= Show;
            ReleaseReward();
        }
    }
}
