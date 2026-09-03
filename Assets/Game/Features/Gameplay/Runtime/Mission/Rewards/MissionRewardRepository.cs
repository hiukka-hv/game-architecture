using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace Game.Gameplay
{
    internal sealed class MissionRewardRepository
    {
        private const string SaveKey = "gameplay_mission_rewards";
        private const int SchemaVersion = 1;

        private readonly IVersionedSaveService _saveService;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);

        private bool _loaded;
        private int _coinBalance;
        private long _lastClaimedSequence;

        public MissionRewardRepository(
            IVersionedSaveService saveService)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
        }

        internal async Task<int> GetCoinBalanceAsync(
            CancellationToken cancellationToken = default)
        {
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                return _coinBalance;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        internal async Task<bool> IsClaimedAsync(
            long missionResultSequence,
            CancellationToken cancellationToken = default)
        {
            RequireSequence(missionResultSequence);
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                return missionResultSequence <= _lastClaimedSequence;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        internal async Task<int> CommitAsync(
            long missionResultSequence,
            int coinAmount,
            CancellationToken cancellationToken = default)
        {
            RequireSequence(missionResultSequence);
            if (coinAmount <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(coinAmount),
                    coinAmount,
                    "Mission reward coin amount must be greater than zero.");
            }

            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                if (missionResultSequence <= _lastClaimedSequence)
                {
                    return _coinBalance;
                }

                int nextBalance = checked(_coinBalance + coinAmount);
                var data = new MissionRewardData
                {
                    CoinBalance = nextBalance,
                    LastClaimedSequence = missionResultSequence,
                };

                await _saveService.SaveAsync(
                    SaveKey,
                    data,
                    SchemaVersion,
                    cancellationToken);

                _coinBalance = nextBalance;
                _lastClaimedSequence = missionResultSequence;
                return _coinBalance;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task EnsureLoadedAsync(
            CancellationToken cancellationToken)
        {
            if (_loaded)
            {
                return;
            }

            VersionedSaveLoadResult<MissionRewardData> result =
                await _saveService.TryLoadAsync<MissionRewardData>(
                    SaveKey,
                    SchemaVersion,
                    cancellationToken);

            switch (result.Status)
            {
                case VersionedSaveLoadStatus.Succeeded:
                    if (result.Value == null)
                    {
                        throw new InvalidOperationException(
                            "Mission reward load succeeded without a value.");
                    }

                    if (result.Value.CoinBalance < 0 ||
                        result.Value.LastClaimedSequence < 0L)
                    {
                        throw new InvalidOperationException(
                            "Mission reward save contains invalid negative values.");
                    }

                    _coinBalance = result.Value.CoinBalance;
                    _lastClaimedSequence =
                        result.Value.LastClaimedSequence;
                    break;

                case VersionedSaveLoadStatus.NotFound:
                    _coinBalance = 0;
                    _lastClaimedSequence = 0L;
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Mission reward save cannot be loaded: " +
                        $"{result.Status}. {result.Error}".Trim());
            }

            _loaded = true;
        }

        private static void RequireSequence(long missionResultSequence)
        {
            if (missionResultSequence <= 0L)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(missionResultSequence),
                    missionResultSequence,
                    "Mission result sequence must be greater than zero.");
            }
        }

        [Serializable]
        private sealed class MissionRewardData
        {
            public int CoinBalance;
            public long LastClaimedSequence;
        }
    }
}
