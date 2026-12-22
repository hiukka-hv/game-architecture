using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Gameplay
{
    // Registers the campaign data and commits level wins for the active profile on the game thread. Without a
    // progress service (isolated tests) nothing is read or saved and the campaign starts at level one.
    internal sealed class LevelCampaignProgress : IPlayerProgressDefinitionContributor, ILevelCampaign,
        ILevelCampaignCurrent
    {
        // One level prefab ships with the template; add levels by raising this and giving each its own address.
        private const int LastLevel = 1;
        private const string Mode = "campaign";
        private static readonly PlayerProgressDataDefinition<Data> Definition =
            new PlayerProgressDataDefinition<Data>("gameplay.level-campaign", 1,
                () => new Data(), value => value.Completed < 0 || value.Completed > LastLevel
                    ? "Invalid level campaign progress." : null, isRequired: false);

        private readonly GamePlayerProgressService _progress;
        private readonly string _address;

        public LevelCampaignProgress()
        {
        }

        public LevelCampaignProgress(GamePlayerProgressService progress, string address)
        {
            _progress = progress;
            _address = address;
        }

        public void RegisterDefinitions(GamePlayerProgressCatalog catalog)
        {
            catalog.Register(Definition);
        }

        public LevelSelection Continue()
        {
            int completed = _progress == null ? 0 : ReadOrDefault(_progress.Session.BeginEdit()).Completed;
            return Select(Math.Min(completed + 1, LastLevel));
        }

        public async Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken token)
        {
            if (_progress == null)
            {
                return run.Selection.Number < LastLevel ? Select(run.Selection.Number + 1) : null;
            }

            PlayerProgressSession session = _progress.Session;
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
            {
                PlayerProgressDraft draft = session.BeginEdit();
                Data data = ReadOrDefault(draft);
                if (data.Completed < run.Selection.Number)
                {
                    data.Completed = run.Selection.Number;
                    draft.Set(Definition, data);
                    PlayerProgressCommitResult result = await operation.CommitAsync(draft, true, token);
                    if (!result.Success)
                    {
                        throw new InvalidOperationException($"Level progress commit rejected: {result.Status}.");
                    }
                }
            }

            return run.Selection.Number < LastLevel ? Select(run.Selection.Number + 1) : null;
        }

        public async Task SetCurrentAsync(int number, CancellationToken token)
        {
            int completed = Math.Max(0, Math.Min(number, LastLevel) - 1);
            if (_progress == null)
            {
                return;
            }

            PlayerProgressSession session = _progress.Session;
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
            {
                PlayerProgressDraft draft = session.BeginEdit();
                Data data = ReadOrDefault(draft);
                if (data.Completed == completed)
                {
                    return;
                }

                data.Completed = completed;
                draft.Set(Definition, data);
                PlayerProgressCommitResult result = await operation.CommitAsync(draft, true, token);
                if (!result.Success)
                {
                    throw new InvalidOperationException($"Level progress commit rejected: {result.Status}.");
                }
            }
        }

        public LevelSelection Preview(int number) => number >= 1 && number <= LastLevel ? Select(number) : null;

        public bool AdvancesOnLoss => false;

        public Task<LevelSelection> CommitLossAsync(LevelRun run, CancellationToken token) =>
            Task.FromResult<LevelSelection>(null);

        private static Data ReadOrDefault(PlayerProgressDraft draft)
        {
            try
            {
                return draft.Read(Definition);
            }
            catch (KeyNotFoundException)
            {
                return new Data();
            }
        }

        private LevelSelection Select(int number)
        {
            return new LevelSelection(Mode, number, _address);
        }

        [Serializable]
        internal sealed class Data
        {
            public int Completed;
        }
    }
}

