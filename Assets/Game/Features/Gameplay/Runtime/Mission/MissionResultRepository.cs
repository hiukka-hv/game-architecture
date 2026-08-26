using System;
using System.Threading;
using System.Threading.Tasks;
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
        private float _bestRemainingSeconds;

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
                    },
                    cancellationToken);

                _bestRemainingSeconds = bestRemainingSeconds;
                return new MissionResult(
                    snapshot,
                    bestRemainingSeconds);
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

            SaveLoadResult<MissionResultData> result =
                await _saveService.TryLoadAsync<MissionResultData>(
                    SaveKey,
                    cancellationToken);

            if (result.Success && result.Value != null)
            {
                _bestRemainingSeconds = Math.Max(
                    0f,
                    result.Value.BestRemainingSeconds);
            }

            _loaded = true;
        }

        [Serializable]
        private sealed class MissionResultData
        {
            public float BestRemainingSeconds;
        }
    }
}
