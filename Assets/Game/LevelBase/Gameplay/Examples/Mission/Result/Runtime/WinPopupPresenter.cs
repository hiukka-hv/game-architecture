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
    public sealed class WinPopupPresenter : Presenter<WinPopupView>
    {
        private readonly ResultPopupNavigationTarget _navigationTarget;
        private readonly ILocalizationService _localization;
        private readonly IUIPopupService _popups;
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _returnRoute;
        private readonly IGameplayLevels _levels;
        private readonly MissionRewardedAdClaimService _rewardClaims;
        private readonly ILogService _logging;

        private MissionResult? _currentResult;
        private MissionRewardClaimResult? _currentRewardState;
        private bool _rewardRequestActive;
        private int _rewardReadVersion;
        private bool _observing;
        private int _activationVersion;
        private bool _navigationRequestActive;

        internal WinPopupPresenter(
            WinPopupView view,
            ResultPopupNavigationTarget navigationTarget,
            ILocalizationService localization,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            IGameplayLevels levels,
            MissionRewardedAdClaimService rewardClaims,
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
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _rewardClaims = rewardClaims
                ?? throw new ArgumentNullException(nameof(rewardClaims));
            _logging = logging
                ?.For<WinPopupPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
            View.SetRewardBusy(false);
            View.SetRewardInteractable(false);
            View.SetRewardVisible(false);
            View.SetNextVisible(false);
        }

        protected override void OnActivate()
        {
            // The base presenter sets IsActive only after this callback returns.
            _observing = true;
            _activationVersion++;
            View.SetReturnToMenuBusy(_navigationRequestActive);
            View.SetReturnToMenuInteractable(!_navigationRequestActive && !_rewardRequestActive);
            RefreshNext();
            View.SetRewardBusy(_rewardRequestActive);
            View.NextRequested += OnNextRequested;
            _levels.OutcomeSettled += OnOutcomeSettled;
            View.RewardRequested += OnRewardRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            _navigationTarget.ResultPrepared += OnResultPrepared;
            _rewardClaims.DataChanged += OnRewardDataChanged;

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
        }

        private async void OnReturnToMenuRequested()
        {
            await LeaveAsync("Returning to menu from the result popup failed.",
                async token => await _routeNavigator.NavigateAsync(_returnRoute, token));
        }

        private async void OnNextRequested()
        {
            await LeaveAsync("Opening the next level from the result popup failed.", async _ =>
            {
                if (!await _levels.NextAsync())
                {
                    throw new InvalidOperationException("The campaign has no next level to open.");
                }
            });
        }

        private async Task LeaveAsync(string failure, Func<CancellationToken, Task> leave)
        {
            if (!_observing || _navigationRequestActive || _rewardRequestActive)
            {
                return;
            }

            _navigationRequestActive = true;
            CancellationToken token = LifetimeToken;
            try
            {
                View.SetReturnToMenuBusy(true);
                View.SetReturnToMenuInteractable(false);
                View.SetRewardInteractable(false);
                RefreshNext();
                await _popups.DismissAllAsync(
                    true,
                    token);
                await leave(token);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(failure, exception);
            }
            finally
            {
                _navigationRequestActive = false;
                RefreshControls();
            }
        }

        private async void OnRewardRequested()
        {
            if (!_observing || _navigationRequestActive || _rewardRequestActive || !_currentResult.HasValue ||
                _currentRewardState?.CanClaim != true)
            {
                return;
            }

            MissionResult result = _currentResult.Value;
            int version = _activationVersion;
            CancellationToken token = LifetimeToken;
            _rewardRequestActive = true;
            _rewardReadVersion++;
            View.SetRewardBusy(true);
            View.SetRewardInteractable(false);
            View.SetReturnToMenuInteractable(false);
            RefreshNext();

            try
            {
                MissionRewardClaimResult rewardState =
                    await _rewardClaims.ClaimAsync(
                        result,
                        token);
                if (IsCurrent(result) && version == _activationVersion)
                {
                    _currentRewardState = rewardState;
                    RenderReward(rewardState);
                }
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Claiming the mission rewarded-ad bonus failed.",
                    exception);
                if (IsCurrent(result) && version == _activationVersion)
                {
                    int balance = _currentRewardState?.CoinBalance ?? 0;
                    _currentRewardState = new MissionRewardClaimResult(
                        MissionRewardClaimResult.OutcomeKind.Failed,
                        balance,
                        exception.Message);
                    RenderReward(_currentRewardState.Value);
                }
            }
            finally
            {
                _rewardRequestActive = false;
                RefreshControls();
                if (_observing && !IsDisposed && _currentResult.HasValue)
                {
                    RefreshRewardState(_currentResult.Value);
                }
            }
        }

        private void OnOutcomeSettled(LevelOutcome outcome)
        {
            // The win counts once it is saved, which can be after the popup opened.
            RefreshNext();
        }

        private void RefreshNext()
        {
            View.SetNextVisible(_levels.HasNext);
            View.SetNextInteractable(!_navigationRequestActive && !_rewardRequestActive);
        }

        private void OnRewardDataChanged()
        {
            _rewardReadVersion++;
            if (_observing && !_rewardRequestActive && _currentResult.HasValue)
            {
                RefreshRewardState(_currentResult.Value);
            }
        }

        private void OnLocaleChanged(string locale)
        {
            if (_currentResult.HasValue)
            {
                Render(_currentResult.Value);
            }

            if (_currentRewardState.HasValue)
            {
                RenderReward(_currentRewardState.Value);
            }
        }

        private void OnResultPrepared(MissionResult result)
        {
            if (_observing)
            {
                SetResult(result);
            }
        }

        private void SetResult(MissionResult result)
        {
            result.Validate();
            _currentResult = result;
            _currentRewardState = null;
            Render(result);
            View.SetRewardVisible(false);
            View.ClearRewardStatus();
            View.SetRewardInteractable(false);
            RefreshRewardState(result);
        }

        private async void RefreshRewardState(MissionResult result)
        {
            int version = ++_rewardReadVersion;
            if (!_observing || result.Sequence <= 0L)
            {
                return;
            }

            CancellationToken token = LifetimeToken;
            try
            {
                MissionRewardClaimResult rewardState =
                    await _rewardClaims.GetStateAsync(
                        result,
                        token);
                if (_observing && IsCurrent(result) && version == _rewardReadVersion)
                {
                    if (_currentRewardState.HasValue &&
                        _currentRewardState.Value.CanClaim == rewardState.CanClaim)
                    {
                        MissionRewardClaimResult previous = _currentRewardState.Value;
                        rewardState = new MissionRewardClaimResult(
                            previous.Outcome, rewardState.CoinBalance, previous.Detail);
                    }
                    _currentRewardState = rewardState;
                    RenderReward(rewardState);
                }
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Loading the mission reward state failed.",
                    exception);
                if (_observing && IsCurrent(result) && version == _rewardReadVersion)
                {
                    _currentRewardState = new MissionRewardClaimResult(
                        MissionRewardClaimResult.OutcomeKind.Failed,
                        0,
                        exception.Message);
                    RenderReward(_currentRewardState.Value);
                }
            }
        }

        private void RenderReward(MissionRewardClaimResult rewardState)
        {
            string statusKey;
            switch (rewardState.Outcome)
            {
                case MissionRewardClaimResult.OutcomeKind.Available:
                    statusKey = "ui.gameplay.result.reward_ready";
                    break;
                case MissionRewardClaimResult.OutcomeKind.Rewarded:
                    statusKey = "ui.gameplay.result.reward_received";
                    break;
                case MissionRewardClaimResult.OutcomeKind.AlreadyClaimed:
                    statusKey = "ui.gameplay.result.reward_claimed";
                    break;
                case MissionRewardClaimResult.OutcomeKind.Unavailable:
                    statusKey = "ui.gameplay.result.reward_unavailable";
                    break;
                case MissionRewardClaimResult.OutcomeKind.NotEarned:
                    statusKey = "ui.gameplay.result.reward_not_earned";
                    break;
                default:
                    statusKey = "ui.gameplay.result.reward_failed";
                    break;
            }

            View.SetRewardStatus(
                statusKey,
                _rewardClaims.CoinAmount,
                rewardState.CoinBalance);
            View.SetRewardVisible(true);
            View.SetRewardBusy(_rewardRequestActive);
            View.SetRewardInteractable(
                !_navigationRequestActive && !_rewardRequestActive && rewardState.CanClaim);
        }

        private bool IsCurrent(MissionResult result) =>
            !IsDisposed && _observing &&
            _currentResult.HasValue &&
            _currentResult.Value.Equals(result);

        private void RefreshControls()
        {
            if (!_observing || IsDisposed)
            {
                return;
            }

            View.SetReturnToMenuBusy(_navigationRequestActive);
            View.SetReturnToMenuInteractable(!_navigationRequestActive && !_rewardRequestActive);
            RefreshNext();
            View.SetRewardBusy(_rewardRequestActive);
            View.SetRewardInteractable(!_navigationRequestActive && !_rewardRequestActive && _currentRewardState?.CanClaim == true);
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
            _observing = false;
            _activationVersion++;
            View.NextRequested -= OnNextRequested;
            _levels.OutcomeSettled -= OnOutcomeSettled;
            View.RewardRequested -= OnRewardRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _navigationTarget.ResultPrepared -= OnResultPrepared;
            _rewardClaims.DataChanged -= OnRewardDataChanged;
            _rewardReadVersion++;
            _currentResult = null;
            _currentRewardState = null;
        }
    }
}
