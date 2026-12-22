using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.Advertising;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionRewardedAdClaimService
    {
        private readonly GameRewardedAds _rewarded;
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
            GameRewardedAds rewarded,
            MissionRewardRepository rewards,
            string placementId,
            int coinAmount)
        {
            _rewarded = rewarded
                ?? throw new ArgumentNullException(nameof(rewarded));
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
                cancellationToken.ThrowIfCancellationRequested();
                using (GamePlayerProgressService.Operation operation = _rewards.AcquireOperation())
                {
                    MissionRewardData data = _rewards.Read(operation);
                    if (!_rewards.IsRecorded(operation, missionResult.Sequence))
                    {
                        return new MissionRewardClaimResult(MissionRewardClaimResult.OutcomeKind.Unavailable, data.CoinBalance);
                    }
                    return new MissionRewardClaimResult(
                        missionResult.Sequence <= data.LastClaimedSequence
                            ? MissionRewardClaimResult.OutcomeKind.AlreadyClaimed
                            : MissionRewardClaimResult.OutcomeKind.Available,
                        data.CoinBalance);
                }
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
                using (GamePlayerProgressService.Operation operation = _rewards.AcquireOperation())
                {
                    return await ClaimUnderOperationAsync(operation, missionResult, cancellationToken);
                }
            }
            finally
            {
                _claimGate.Release();
            }
        }

        private async Task<MissionRewardClaimResult> ClaimUnderOperationAsync(
            GamePlayerProgressService.Operation operation,
            MissionResult missionResult,
            CancellationToken cancellationToken)
        {
            MissionRewardData initial = _rewards.Read(operation);
            if (!_rewards.IsRecorded(operation, missionResult.Sequence))
            {
                return new MissionRewardClaimResult(MissionRewardClaimResult.OutcomeKind.Unavailable, initial.CoinBalance);
            }
            if (missionResult.Sequence <= initial.LastClaimedSequence)
            {
                return new MissionRewardClaimResult(
                    MissionRewardClaimResult.OutcomeKind.AlreadyClaimed,
                    initial.CoinBalance);
            }

            // A removed rewarded format is allowed and earns the reward without an ad.
            AdvertisingAccessDecision access =
                _rewarded.CanShow(_placementId);
            if (!access.Allowed)
            {
                return new MissionRewardClaimResult(
                    MissionRewardClaimResult.OutcomeKind.Unavailable,
                    initial.CoinBalance,
                    access.Reason);
            }

            cancellationToken.ThrowIfCancellationRequested();
            // Ownership transfers here. A caller may leave the popup, but
            // an earned provider reward must still reach its durable commit.
            AdvertisingShowResult showResult =
                await _rewarded.ShowResultAsync(
                    _placementId,
                    null,
                    CancellationToken.None);

            if (!showResult.RewardEarned)
            {
                return new MissionRewardClaimResult(
                    GetUnearnedOutcome(showResult.Status),
                    _rewards.Read(operation).CoinBalance,
                    showResult.Message);
            }

            int balance = await _rewards.CommitAsync(
                operation,
                missionResult.Sequence,
                _coinAmount,
                CancellationToken.None);
            return new MissionRewardClaimResult(
                MissionRewardClaimResult.OutcomeKind.Rewarded,
                balance);
        }

        private static MissionRewardClaimResult.OutcomeKind GetUnearnedOutcome(AdvertisingShowStatus status)
        {
            switch (status)
            {
                case AdvertisingShowStatus.Failed:
                    return MissionRewardClaimResult.OutcomeKind.Failed;
                case AdvertisingShowStatus.NotReady:
                    return MissionRewardClaimResult.OutcomeKind.Unavailable;
                default:
                    return MissionRewardClaimResult.OutcomeKind.NotEarned;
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
