using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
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
        private long _debugRevision;
        private int _coinBalance;
        private long _lastClaimedSequence;

        public MissionRewardRepository(
            IVersionedSaveService saveService)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
        }

        internal event Action Changed;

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
                _debugRevision++;
                _lastClaimedSequence = missionResultSequence;
                NotifyChanged();
                return _coinBalance;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        internal async Task<DebugDataSnapshot> ReadDebugDataAsync(CancellationToken cancellationToken)
        {
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await EnsureLoadedAsync(cancellationToken);
                return CreateDebugSnapshot();
            }
            finally
            {
                _operationGate.Release();
            }
        }

        internal async Task<DebugDataApplyResult> WriteDebugDataAsync(
            DebugDataSnapshot baseline, MissionRewardData data, bool persist, CancellationToken cancellationToken)
        {
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await EnsureLoadedAsync(cancellationToken);
                if (baseline == null)
                {
                    throw new ArgumentNullException(nameof(baseline));
                }
                baseline.RequireCurrent(CreateDebugSnapshot());
                if (data == null || data.CoinBalance < 0 || data.LastClaimedSequence < 0L)
                {
                    throw new ArgumentException("Reward data must contain non-negative values.");
                }
                // Copy caller-owned data before the first asynchronous boundary.
                MissionRewardData next = new MissionRewardData
                {
                    CoinBalance = data.CoinBalance,
                    LastClaimedSequence = data.LastClaimedSequence
                };
                cancellationToken.ThrowIfCancellationRequested();
                if (persist)
                {
                    try
                    {
                        await _saveService.SaveAsync(SaveKey, next, SchemaVersion, cancellationToken);
                    }
                    catch (Exception exception)
                    {
                        return new DebugDataApplyResult(
                            CreateDebugSnapshot(), false, true, null, exception.Message);
                    }
                }
                // No cancellation gap between a successful persistent commit and live synchronization.
                bool changed = _coinBalance != next.CoinBalance || _lastClaimedSequence != next.LastClaimedSequence;
                _coinBalance = next.CoinBalance;
                _lastClaimedSequence = next.LastClaimedSequence;
                _debugRevision++;
                if (changed)
                {
                    NotifyChanged();
                }
                return DebugDataApplyResult.Applied(CreateDebugSnapshot(), persist);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private DebugDataSnapshot CreateDebugSnapshot()
        {
            return new DebugDataSnapshot(this, _debugRevision, new DebugDataDocument(new MissionRewardData
            {
                CoinBalance = _coinBalance,
                LastClaimedSequence = _lastClaimedSequence
            }));
        }

        private void NotifyChanged()
        {
            // Observers cannot undo a committed data change or turn it into a failed write.
            Delegate[] handlers = Changed?.GetInvocationList();
            if (handlers == null)
            {
                return;
            }
            foreach (Delegate handler in handlers)
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Trace.TraceError("Reward state observer failed: " + exception);
                }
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

    }
}
