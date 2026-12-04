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
        private readonly MissionRewardedAdClaimService _rewardClaims;
        private readonly ILogService _logging;

        private MissionResult? _currentResult;
        private MissionRewardClaimResult? _currentRewardState;
        private bool _rewardRequestActive;
        private int _rewardReadVersion;
        private bool _observing;
        private int _activationVersion;
        private bool _navigationRequestActive;
        private readonly IGameplayLevels _levels;

        internal ResultPopupPresenter(
            ResultPopupView view,
            ResultPopupNavigationTarget navigationTarget,
            ILocalizationService localization,
            IUIPopupService popups,
            IApplicationRouteNavigator routeNavigator,
            ApplicationRoute returnRoute,
            MissionRewardedAdClaimService rewardClaims,
            ILogService logging,
            IGameplayLevels levels = null)
            : base(view)
        {
            _levels = levels;
            _navigationTarget = navigationTarget
                ?? throw new ArgumentNullException(nameof(navigationTarget));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _returnRoute = returnRoute
                ?? throw new ArgumentNullException(nameof(returnRoute));
            _rewardClaims = rewardClaims
                ?? throw new ArgumentNullException(nameof(rewardClaims));
            _logging = logging
                ?.For<ResultPopupPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
            View.SetRewardBusy(false);
            View.SetRewardInteractable(false);
            View.SetRewardVisible(false);
        }

        protected override void OnActivate()
        {
            // The base presenter sets IsActive only after this callback returns.
            _observing = true;
            _activationVersion++;
            View.SetReturnToMenuBusy(_navigationRequestActive);
            View.SetReturnToMenuInteractable(!_navigationRequestActive && !_rewardRequestActive);
            View.SetRewardBusy(_rewardRequestActive);
            View.RewardRequested += OnRewardRequested;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            View.RetryRequested += OnRetryRequested;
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

        private async void OnRetryRequested()
        {
            if (!_observing || _navigationRequestActive || _rewardRequestActive || _levels == null)
            {
                return;
            }

            _navigationRequestActive = true;
            CancellationToken token = LifetimeToken;
            try
            {
                View.SetRetryInteractable(false);
                await _popups.DismissAllAsync(true, token);
                await _levels.RetryAsync();
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Retrying the level from the result popup failed.", exception);
            }
            finally
            {
                _navigationRequestActive = false;
                if (_observing && !IsDisposed)
                {
                    View.SetRetryInteractable(true);
                }

                RefreshControls();
            }
        }

        private async void OnReturnToMenuRequested()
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
                await _popups.DismissAllAsync(
                    true,
                    token);
                await _routeNavigator.NavigateAsync(
                    _returnRoute,
                    token);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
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
            View.SetRetryVisible(_levels != null && !result.Snapshot.IsSuccessful);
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
            View.RewardRequested -= OnRewardRequested;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            View.RetryRequested -= OnRetryRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _navigationTarget.ResultPrepared -= OnResultPrepared;
            _rewardClaims.DataChanged -= OnRewardDataChanged;
            _rewardReadVersion++;
            _currentResult = null;
            _currentRewardState = null;
        }
    }
}
