using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace Game.Gameplay
{
    internal sealed class MissionResultRepository
    {
        private const string SaveKey = "gameplay.mission.best";

        private readonly ISaveService _saveService;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);

        private bool _loaded;

        internal MissionSnapshot? Latest { get; private set; }
        internal float BestRemainingSeconds { get; private set; }

        public MissionResultRepository(ISaveService saveService)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
        }

        internal async Task RecordAsync(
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
                Latest = snapshot;

                if (snapshot.IsSuccessful)
                {
                    BestRemainingSeconds = Math.Max(
                        BestRemainingSeconds,
                        snapshot.RemainingSeconds);
                }

                await _saveService.SaveAsync(
                    SaveKey,
                    new MissionResultData
                    {
                        BestRemainingSeconds = BestRemainingSeconds,
                    },
                    cancellationToken);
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
                BestRemainingSeconds = Math.Max(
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
