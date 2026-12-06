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
    }
}
