using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Gameplay
{
    /// <summary>
    /// A mode's campaign driven by its <see cref="LevelCatalog"/>: the player's level number grows without bound,
    /// the catalog maps it to a level prefab (looping as configured), and progress is saved per mode id. Without a
    /// progress service (isolated tests) progress stays in memory. Main thread only.
    /// </summary>
    public sealed class LevelCampaign : ILevelCampaign, ILevelCampaignCurrent
    {
        private static readonly Dictionary<string, PlayerProgressDataDefinition<Data>> Definitions =
            new Dictionary<string, PlayerProgressDataDefinition<Data>>(StringComparer.Ordinal);

        private readonly string _modeId;
        private readonly LevelCatalog _catalog;
        private readonly GamePlayerProgressService _progress;
        private readonly Func<string, string> _remote;
        private int _completedInMemory;

        /// <param name="remote">Reads a remote config string by key, for level variants; null without remote config.</param>
        public LevelCampaign(string modeId, LevelCatalog catalog, GamePlayerProgressService progress,
            Func<string, string> remote = null)
        {
            _remote = remote;
            _modeId = !string.IsNullOrWhiteSpace(modeId) ? modeId : throw new ArgumentException("A mode id is required.");
            _catalog = catalog != null && catalog.Count > 0
                ? catalog : throw new ArgumentException($"Mode '{modeId}' has no levels in its catalog.");
            _progress = progress;
        }

        public bool AdvancesOnLoss => _catalog.NextLevelWhenLose;

        /// <summary>The saved progress definition of a mode; the same instance for the same id.</summary>
        public static PlayerProgressDataDefinition<Data> DefinitionFor(string modeId)
        {
            if (!Definitions.TryGetValue(modeId, out PlayerProgressDataDefinition<Data> definition))
            {
                definition = new PlayerProgressDataDefinition<Data>($"gameplay.campaign.{modeId}", 1, () => new Data(),
                    value => value.Completed < 0 ? "Invalid level campaign progress." : null, isRequired: false);
                Definitions.Add(modeId, definition);
            }

            return definition;
        }

        public LevelSelection Continue()
        {
            int next = Completed() + 1;
            return Preview(next) ?? Preview(_catalog.Count);
        }

        public LevelSelection Preview(int number) =>
            _catalog.Has(number) ? new LevelSelection(_modeId, number, _catalog.AddressOf(number) + Variant()) : null;

        /// <summary>The highest level number of <paramref name="modeId"/> the player has passed.</summary>
        public static int CompletedOf(string modeId, GamePlayerProgressService progress)
        {
            if (progress == null)
            {
                return 0;
            }

            try
            {
                return progress.Session.BeginEdit().Read(DefinitionFor(modeId)).Completed;
            }
            catch (KeyNotFoundException)
            {
                return 0;
            }
        }

        private string Variant()
        {
            string key = _catalog.RemoteVariantKey;
            return string.IsNullOrWhiteSpace(key) || _remote == null ? string.Empty : _remote(key.Trim()) ?? string.Empty;
        }

        public async Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken)
        {
            await SaveAsync(run.Selection.Number, cancellationToken);
            return Preview(run.Selection.Number + 1);
        }

        public async Task<LevelSelection> CommitLossAsync(LevelRun run, CancellationToken cancellationToken)
        {
            if (!AdvancesOnLoss)
            {
                return null;
            }

            await SaveAsync(run.Selection.Number, cancellationToken);
            return Preview(run.Selection.Number + 1);
        }

        private int Completed()
        {
            return _progress == null ? _completedInMemory : Read(_progress.Session.BeginEdit()).Completed;
        }

        /// <summary>Saves <paramref name="number"/> as the next level to play, lower than the progress or not.</summary>
        public Task SetCurrentAsync(int number, CancellationToken cancellationToken) =>
            WriteAsync(Math.Max(0, number - 1), true, cancellationToken);

        private Task SaveAsync(int number, CancellationToken cancellationToken) =>
            WriteAsync(number, false, cancellationToken);

        private async Task WriteAsync(int number, bool allowLower, CancellationToken cancellationToken)
        {
            if (_progress == null)
            {
                _completedInMemory = allowLower ? number : Math.Max(_completedInMemory, number);
                return;
            }

            PlayerProgressSession session = _progress.Session;
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
            {
                PlayerProgressDraft draft = session.BeginEdit();
                Data data = Read(draft);
                if (data.Completed == number || (!allowLower && data.Completed > number))
                {
                    return;
                }

                data.Completed = number;
                draft.Set(DefinitionFor(_modeId), data);
                PlayerProgressCommitResult result = await operation.CommitAsync(draft, true, cancellationToken);
                if (!result.Success)
                {
                    throw new InvalidOperationException($"Saving progress of mode '{_modeId}' failed: {result.Status}.");
                }
            }
        }

        private Data Read(PlayerProgressDraft draft)
        {
            try
            {
                return draft.Read(DefinitionFor(_modeId));
            }
            catch (KeyNotFoundException)
            {
                return new Data();
            }
        }

        /// <summary>Saved campaign progress: the highest level number passed.</summary>
        [Serializable]
        public sealed class Data
        {
            public int Completed;
        }
    }

    /// <summary>Registers the saved progress definition of every mode that has a level catalog.</summary>
    internal sealed class LevelCampaignDefinitions : IPlayerProgressDefinitionContributor
    {
        private readonly IReadOnlyList<string> _modeIds;

        public LevelCampaignDefinitions(IReadOnlyList<string> modeIds) => _modeIds = modeIds;

        public void RegisterDefinitions(GamePlayerProgressCatalog catalog)
        {
            foreach (string modeId in _modeIds)
            {
                catalog.Register(LevelCampaign.DefinitionFor(modeId));
            }
        }
    }
}
