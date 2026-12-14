using System;
using System.Linq;

namespace Game.Gameplay
{
    /// <summary>Chooses which mode the next gameplay route opens, for example the daily challenge from the menu.</summary>
    public interface IGameplayModeSelector
    {
        /// <summary>The chosen mode id, or null for the catalog's default mode.</summary>
        string SelectedModeId { get; }

        event Action<string> Changed;

        /// <summary>Selects a mode of the catalog by id, or the default mode for null.</summary>
        void Select(string modeId);

        /// <summary>Whether a mode is open: its unlock level was reached in the mode that unlocks it.</summary>
        bool IsUnlocked(string modeId, Game.Persistent.GamePlayerProgressService progress);
    }

    /// <summary>The selected mode of the gameplay route, checked against the configured catalog. Main thread only.</summary>
    internal sealed class GameplayModeSelector : IGameplayModeSelector
    {
        private readonly LevelModeCatalog _catalog;

        public GameplayModeSelector(LevelModeCatalog catalog) => _catalog = catalog;

        public string SelectedModeId { get; private set; }

        public event Action<string> Changed;

        public void Select(string modeId)
        {
            if (modeId != null && (_catalog == null || _catalog.Modes.All(mode => mode == null || mode.ModeId != modeId)))
            {
                throw new ArgumentException($"The level mode catalog has no mode '{modeId}'.", nameof(modeId));
            }

            if (SelectedModeId == modeId)
            {
                return;
            }

            SelectedModeId = modeId;
            Changed?.Invoke(modeId);
        }

        public bool IsUnlocked(string modeId, Game.Persistent.GamePlayerProgressService progress)
        {
            LevelModeDefinition mode = _catalog?.Modes.FirstOrDefault(entry => entry != null && entry.ModeId == modeId);
            if (mode == null || mode.UnlockAtLevel <= 1)
            {
                return mode != null || modeId == null;
            }

            string by = string.IsNullOrWhiteSpace(mode.UnlockByModeId)
                ? LevelModeCatalog.Resolve(_catalog).ModeId : mode.UnlockByModeId;
            return LevelCampaign.CompletedOf(by, progress) + 1 >= mode.UnlockAtLevel;
        }
    }
}
