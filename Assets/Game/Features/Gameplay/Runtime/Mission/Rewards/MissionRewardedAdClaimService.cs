using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace Game.Gameplay
{
    internal sealed class MissionRewardedAdClaimService
    {
        private readonly IAdvertisingService _advertising;
        private readonly MissionRewardRepository _rewards;
        private readonly string _placementId;
        private readonly int _coinAmount;
        private readonly SemaphoreSlim _claimGate =
            new SemaphoreSlim(1, 1);

        public int CoinAmount => _coinAmount;

        internal event Action DataChanged
        {
            add { _rewards.Changed += value; }
            remove { _rewards.Changed -= value; }
        }

        public MissionRewardedAdClaimService(
            IAdvertisingService advertising,
            MissionRewardRepository rewards,
            string placementId,
            int coinAmount)
        {
            _advertising = advertising
                ?? throw new ArgumentNullException(nameof(advertising));
            _rewards = rewards
                ?? throw new ArgumentNullException(nameof(rewards));
            _placementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            if (coinAmount <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(coinAmount),
                    coinAmount,
                    "Mission rewarded-ad coin amount must be greater than zero.");
            }

            _coinAmount = coinAmount;
        }

        internal async Task<MissionRewardClaimResult> GetStateAsync(
            MissionResult missionResult,
            CancellationToken cancellationToken = default)
        {
            RequireClaimableResult(missionResult);
            await _claimGate.WaitAsync(cancellationToken);
            try
            {
                bool isClaimed = await _rewards.IsClaimedAsync(
                    missionResult.Sequence,
                    cancellationToken);
                int balance = await _rewards.GetCoinBalanceAsync(
                    cancellationToken);

                return new MissionRewardClaimResult(
                    isClaimed
                        ? MissionRewardClaimResult.OutcomeKind.AlreadyClaimed
                        : MissionRewardClaimResult.OutcomeKind.Available,
                    balance);
            }
            finally
            {
                _claimGate.Release();
            }
        }

        internal async Task<MissionRewardClaimResult> ClaimAsync(
            MissionResult missionResult,
            CancellationToken cancellationToken = default)
        {
            RequireClaimableResult(missionResult);
            await _claimGate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (await _rewards.IsClaimedAsync(
                        missionResult.Sequence,
                        cancellationToken))
                {
                    return new MissionRewardClaimResult(
                        MissionRewardClaimResult.OutcomeKind.AlreadyClaimed,
                        await _rewards.GetCoinBalanceAsync(cancellationToken));
                }

                AdvertisingAccessDecision access =
                    _advertising.CanShow(_placementId);
                if (!access.Allowed)
                {
                    return new MissionRewardClaimResult(
                        MissionRewardClaimResult.OutcomeKind.Unavailable,
                        await _rewards.GetCoinBalanceAsync(cancellationToken),
                        access.Reason);
                }

                // Ownership transfers here. A caller may leave the popup, but
                // an earned provider reward must still reach its durable commit.
                AdvertisingShowResult showResult =
                    await _advertising.ShowAsync(
                        _placementId,
                        CancellationToken.None);

                if (!showResult.RewardEarned)
                {
                    MissionRewardClaimResult.OutcomeKind outcome =
                        showResult.Status == AdvertisingShowStatus.Failed
                            ? MissionRewardClaimResult.OutcomeKind.Failed
                            : showResult.Status == AdvertisingShowStatus.NotReady
                                ? MissionRewardClaimResult.OutcomeKind.Unavailable
                                : MissionRewardClaimResult.OutcomeKind.NotEarned;
                    return new MissionRewardClaimResult(
                        outcome,
                        await _rewards.GetCoinBalanceAsync(
                            CancellationToken.None),
                        showResult.Message);
                }

                int balance = await _rewards.CommitAsync(
                    missionResult.Sequence,
                    _coinAmount,
                    CancellationToken.None);
                return new MissionRewardClaimResult(
                    MissionRewardClaimResult.OutcomeKind.Rewarded,
                    balance);
            }
            finally
            {
                _claimGate.Release();
            }
        }

        private static void RequireClaimableResult(
            MissionResult missionResult)
        {
            missionResult.Validate();
            if (missionResult.Sequence <= 0L)
            {
                throw new ArgumentException(
                    "A rewarded-ad claim requires a persisted mission result.",
                    nameof(missionResult));
            }
        }
    }
}
