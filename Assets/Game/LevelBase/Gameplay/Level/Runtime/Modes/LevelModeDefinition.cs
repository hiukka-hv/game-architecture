using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.Inspector;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Authored description of one mode: its id, its rules class and the popups it overrides. Empty popup routes
    /// use the gameplay defaults. Create it from the Create menu and list it in a <see cref="LevelModeCatalog"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Gameplay/Level Mode", fileName = "LevelMode")]
    public sealed class LevelModeDefinition : ScriptableObject
    {
        [SerializeField] private string modeId = "campaign";
        [SerializeReference, SubclassSelector] private LevelMode mode = new DefaultLevelMode();

        [SerializeField]
        [Tooltip("The levels of this mode. Empty uses the gameplay config's single level, or the mode's own campaign.")]
        private LevelCatalog levels;

        [SerializeField, Min(0)]
        [Tooltip("The mode opens once the player reaches this level of the unlocking mode; 0 or 1 is always open.")]
        private int unlockAtLevel;

        [SerializeField]
        [Tooltip("The mode whose progress unlocks this one; empty uses the catalog's default mode.")]
        private string unlockByModeId;
        [SerializeField, Min(0f)]
        [Tooltip("Seconds between a win and the result being shown, so the board can finish its feedback.")]
        private float winDelay = 1f;

        [SerializeField, Min(0f)]
        [Tooltip("Seconds between a loss and the result being shown.")]
        private float loseDelay = 0.5f;

        [SerializeField]
        [Tooltip("What a won level gives, once per level: a reward kind the Rewards handlers name (coin…) and an amount.")]
        private List<LevelWinReward> winRewards = new List<LevelWinReward>();

        [SerializeField, PopupRoute] private string winPopupRoute;
        [SerializeField, PopupRoute] private string losePopupRoute;
        [SerializeField, PopupRoute] private string pausePopupRoute;

        public string ModeId => modeId;
        public LevelMode Mode => mode ?? (mode = new DefaultLevelMode());
        public LevelCatalog Levels => levels;
        public int UnlockAtLevel => unlockAtLevel;
        public float WinDelay => winDelay;
        public float LoseDelay => loseDelay;
        public string UnlockByModeId => unlockByModeId;

        /// <summary>The rewards a won level gives; empty when the mode gives none.</summary>
        public IReadOnlyList<RewardItem> WinRewards =>
            (winRewards ?? new List<LevelWinReward>()).Where(reward => reward != null).Select(reward => reward.ToItem())
            .ToList();

        public string WinPopupRoute(string fallback) => Pick(winPopupRoute, fallback);

        public string LosePopupRoute(string fallback) => Pick(losePopupRoute, fallback);

        public string PausePopupRoute(string fallback) => Pick(pausePopupRoute, fallback);

        internal static LevelModeDefinition CreateDefault(string id)
        {
            var definition = CreateInstance<LevelModeDefinition>();
            definition.name = id;
            definition.modeId = id;
            definition.hideFlags = HideFlags.DontSave;
            return definition;
        }

        private static string Pick(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }
    }

    /// <summary>One reward a won level gives, as authored on a <see cref="LevelModeDefinition"/>.</summary>
    [Serializable]
    public sealed class LevelWinReward
    {
        [SerializeField] private string kind = "coin";
        [SerializeField, Min(1)] private long amount = 100;

        public LevelWinReward()
        {
        }

        public LevelWinReward(string kind, long amount)
        {
            this.kind = kind;
            this.amount = amount;
        }

        public RewardItem ToItem() => new RewardItem(kind, amount);
    }
}
