using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Systems.Save;

namespace Game.Gameplay
{
    internal sealed class MissionResultRepository
    {
        private const string SaveKey = "gameplay_mission_best";

        private readonly ISaveService _saveService;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);

        private bool _loaded;
        private long _debugRevision;
        private float _bestRemainingSeconds;
        private long _lastSequence;

        public MissionResultRepository(ISaveService saveService)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
        }

        internal async Task<MissionResult> RecordAsync(
            MissionSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            if (!snapshot.IsCompleted)
            {
                throw new ArgumentException(
                    "Only completed mission snapshots can be recorded.",
                    nameof(snapshot));
            }

            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                long sequence = checked(_lastSequence + 1L);
                float bestRemainingSeconds = _bestRemainingSeconds;
                if (snapshot.IsSuccessful)
                {
                    bestRemainingSeconds = Math.Max(
                        bestRemainingSeconds,
                        snapshot.RemainingSeconds);
                }

                await _saveService.SaveAsync(
                    SaveKey,
                    new MissionResultData
                    {
                        BestRemainingSeconds = bestRemainingSeconds,
                        LastSequence = sequence,
                    },
                    cancellationToken);

                _bestRemainingSeconds = bestRemainingSeconds;
                _debugRevision++;
                _lastSequence = sequence;
                return new MissionResult(
                    sequence,
                    snapshot,
                    bestRemainingSeconds);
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
            DebugDataSnapshot baseline, MissionResultData data, bool persist, CancellationToken cancellationToken)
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
                if (data == null)
                {
                    throw new ArgumentNullException(nameof(data));
                }
                float nextValue = data.BestRemainingSeconds;
                long nextSequence = data.LastSequence;
                if (nextValue < 0f || float.IsNaN(nextValue) || float.IsInfinity(nextValue) ||
                    nextSequence < 0L || nextSequence == long.MaxValue)
                {
                    throw new ArgumentException("Result data is outside the supported range.");
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (persist)
                {
                    try
                    {
                        await _saveService.SaveAsync(
                            SaveKey,
                            new MissionResultData { BestRemainingSeconds = nextValue, LastSequence = nextSequence },
                            cancellationToken);
                    }
                    catch (Exception exception)
                    {
                        return new DebugDataApplyResult(
                            CreateDebugSnapshot(), false, true, null, exception.Message);
                    }
                }
                // After persistence commits, synchronize live state even if cancellation arrives late.
                _bestRemainingSeconds = nextValue;
                _lastSequence = nextSequence;
                _debugRevision++;
                return DebugDataApplyResult.Applied(CreateDebugSnapshot(), persist);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private DebugDataSnapshot CreateDebugSnapshot()
        {
            return new DebugDataSnapshot(this, _debugRevision, new DebugDataDocument(new MissionResultData
            {
                BestRemainingSeconds = _bestRemainingSeconds,
                LastSequence = _lastSequence
            }));
        }

        private async Task EnsureLoadedAsync(
            CancellationToken cancellationToken)
        {
            if (_loaded)
            {
                return;
            }

            SaveLoadResult<MissionResultData> result =
                await _saveService.TryLoadAsync<MissionResultData>(
                    SaveKey,
                    cancellationToken);

            if (result.Success && result.Value != null)
            {
                _bestRemainingSeconds = Math.Max(
                    0f,
                    result.Value.BestRemainingSeconds);
                _lastSequence = Math.Max(
                    0L,
                    result.Value.LastSequence);
            }

            _loaded = true;
        }

    }
}
