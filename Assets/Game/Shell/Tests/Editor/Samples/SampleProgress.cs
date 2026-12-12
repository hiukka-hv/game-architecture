using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Samples
{
    [Serializable]
    internal sealed class SampleResultData
    {
        public long LastSequence;
    }

    [Serializable]
    internal sealed class SampleRewardData
    {
        public int CoinBalance;
        public long LastClaimedSequence;
    }

    /// <summary>
    /// Two related progress sections with a cross-section rule, standing in for a game template's data.
    /// </summary>
    internal static class SampleProgressDefinitions
    {
        internal static readonly PlayerProgressDataDefinition<SampleResultData> Results =
            new PlayerProgressDataDefinition<SampleResultData>("sample.results", 1,
                () => new SampleResultData(),
                data => data.LastSequence < 0 ? "Invalid sample result data." : null);

        internal static readonly PlayerProgressDataDefinition<SampleRewardData> Rewards =
            new PlayerProgressDataDefinition<SampleRewardData>("sample.rewards", 1,
                () => new SampleRewardData(),
                data => data.CoinBalance < 0 || data.LastClaimedSequence < 0 ? "Invalid sample reward data." : null);

        internal static void Register(GamePlayerProgressCatalog catalog)
        {
            catalog.Register(Results);
            catalog.Register(Rewards);
            catalog.AddValidation(snapshot =>
                catalog.Registry.Read(snapshot, Rewards).LastClaimedSequence >
                catalog.Registry.Read(snapshot, Results).LastSequence
                    ? "A reward cannot reference an unrecorded result." : null);
        }
    }

    /// <summary>A consumer bound to one progress session, which must stop working once that session is replaced.</summary>
    internal sealed class SampleResultRepository
    {
        private readonly GamePlayerProgressService _progress;
        private readonly PlayerProgressSession _session;

        internal SampleResultRepository(GamePlayerProgressService progress)
        {
            _progress = progress;
            _session = progress.Session;
        }

        internal async Task<long> RecordAsync()
        {
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(_session))
            {
                PlayerProgressDraft draft = _session.BeginEdit();
                SampleResultData data = draft.Read(SampleProgressDefinitions.Results);
                data.LastSequence++;
                draft.Set(SampleProgressDefinitions.Results, data);
                PlayerProgressCommitResult commit = await operation.CommitAsync(draft, true);
                if (!commit.Success)
                {
                    throw new InvalidOperationException($"Sample commit rejected: {commit.Status}.");
                }

                return data.LastSequence;
            }
        }
    }

    internal sealed class SampleLegacyImporter : IPlayerProgressLegacyImporter
    {
        internal const string ResultKey = "sample_legacy_results";

        public async Task<bool> StageAsync(PlayerProgressDraft draft, ISaveService save,
            IVersionedSaveService versionedSave, CancellationToken cancellationToken = default)
        {
            SaveLoadResult<SampleResultData> results =
                await save.TryLoadAsync<SampleResultData>(ResultKey, cancellationToken);
            if (results.Status == SaveLoadStatus.NotFound)
            {
                return false;
            }

            if (!results.Success || results.Value == null)
            {
                throw new InvalidOperationException("Legacy data is unreadable.");
            }

            draft.Set(SampleProgressDefinitions.Results, results.Value);
            return true;
        }
    }
}
