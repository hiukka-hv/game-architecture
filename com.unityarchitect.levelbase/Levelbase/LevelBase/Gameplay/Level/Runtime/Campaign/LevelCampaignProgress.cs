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
            int number = run.Selection.Number;
            await SaveAsync(completed => Math.Max(completed, number), token);
            return number < LastLevel ? Select(number + 1) : null;
        }

        public Task SetCurrentAsync(int number, CancellationToken token)
        {
            int current = Math.Max(0, Math.Min(number, LastLevel) - 1);
            return SaveAsync(_ => current, token);
        }

        private Task SaveAsync(Func<int, int> change, CancellationToken token)
        {
            if (_progress == null)
            {
                return Task.CompletedTask;
            }

            return PlayerProgressEdit.RunAsync(_progress, draft =>
            {
                Data data = ReadOrDefault(draft);
                int completed = change(data.Completed);
                if (completed == data.Completed)
                {
                    return false;
                }

                data.Completed = completed;
                draft.Set(Definition, data);
                return true;
            }, token);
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

