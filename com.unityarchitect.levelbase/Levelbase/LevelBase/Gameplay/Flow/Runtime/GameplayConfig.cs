using System;
using Game.ApplicationRouting;
using Game.Tracking;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Input;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.RemoteConfig;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UnityArchitect.Game.Template.Tests")]

namespace Game.Gameplay
{
    [CreateAssetMenu(
        fileName = "GameplayConfig",
        menuName = "Unity Architect/Gameplay/Gameplay Config")]
    public sealed class GameplayConfig : ScriptableObject
    {
        [Header("Route")]
        [SerializeField]
        private ApplicationRoute route;

        [SerializeField]
        [Tooltip("Where leaving a level goes. Empty returns to the application's first route, so a game that " +
                 "replaces the Menu returns to its own Menu.")]
        private ApplicationRoute returnRoute;

        [SerializeField, Min(0)]
        [Tooltip("From this level on, the next button of a won level returns to the return route instead of opening " +
                 "the next level; the interstitial still shows first. 0 always opens the next level.")]
        private int returnHomeFromLevel;

        [Header("Modes")]
        [SerializeField]
        [Tooltip("The modes this game offers. Empty runs every level with the rule-free default mode.")]
        private LevelModeCatalog modeCatalog;

        [Header("Addressable Content")]
        [SerializeField]
        [ResourceAddress(typeof(GameObject))]
        private string levelAddress;

        [Header("Presentation")]
        [SerializeField]
        [PopupRoute]
        private string pausePopupRoute = "gameplay.pause";

        [SerializeField]
        [PopupRoute]
        [Tooltip("The result popup for modes without their own win or lose popup route.")]
        private string levelResultPopupRoute = "gameplay.level-result";

        [SerializeField]
        [Tooltip("Covers the screen while a retry replaces the level, so it does not cut. Empty retries without a " +
                 "cover.")]
        private LevelTransitionFade levelTransition;

        [Header("Input")]
        [SerializeField]
        [InputMapId]
        private string gameplayInputMapId = "Gameplay";

        [SerializeField]
        [InputActionId(nameof(gameplayInputMapId))]
        private string returnToMenuActionId = "ReturnToMenu";

        [Header("Advertising")]
        [SerializeField]
        [AdvertisingPlacementId(AdvertisingBehavior.Fullscreen)]
        [Tooltip("The interstitial shown when the player goes from a won level to the next. Empty shows none. " +
            "Leave the placement's minimum interval at 0: the cooldown below replaces it.")]
        private string levelWinInterstitialPlacementId = string.Empty;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Ad)]
        [Tooltip("The placement the level win interstitial's ad events report.")]
        private string levelWinInterstitialTrackingPlacement = "level_end";

        [SerializeField, TrackingPlacement(TrackingPlacementKind.ResourceEarn)]
        [Tooltip("The placement resource_earn reports for the rewards paid when a level is won.")]
        private string levelWinRewardPlacement = "level_win";

        [SerializeField]
        [AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]
        [Tooltip("The rewarded ad the level result popup offers to pay a win's rewards once more. Empty offers none.")]
        private string levelWinDoublePlacementId = string.Empty;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Ad)]
        [Tooltip("The placement the win double's ad events and resource_earn report; empty reports the ad placement.")]
        private string levelWinDoubleTrackingPlacement = string.Empty;

        [SerializeField, Min(1)]
        [Tooltip("The first level whose win offers the double.")]
        private int levelWinDoubleFirstLevel = 1;

        [SerializeField]
        [RemoteConfigKey(RemoteConfigValueType.Integer)]
        [Tooltip("Optional remote config key replacing the first level that offers the double.")]
        private string levelWinDoubleFirstLevelKey = string.Empty;

        [SerializeField, Min(1)]
        [Tooltip("The first level whose win can be followed by the interstitial.")]
        private int interstitialFirstLevel = 8;

        [SerializeField, Min(1)]
        [Tooltip("Won levels between two interstitials; 1 tries after every win.")]
        private int interstitialLevelInterval = 2;

        [SerializeField]
        [Tooltip("Show the interstitial on the first win that meets the first level and cooldown, without waiting " +
            "for the level interval; the interval counts from that show on.")]
        private bool interstitialShowOnFirstDueWin;

        [SerializeField, Min(0)]
        [Tooltip("Seconds after an interstitial closed before the next one may show.")]
        private int interstitialCooldownSeconds = 100;

        [SerializeField]
        [RemoteConfigKey(RemoteConfigValueType.Integer)]
        [Tooltip("Optional remote config key replacing the first level.")]
        private string interstitialFirstLevelKey = "inter_first_level";

        [SerializeField]
        [RemoteConfigKey(RemoteConfigValueType.Integer)]
        [Tooltip("Optional remote config key replacing the level interval.")]
        private string interstitialLevelIntervalKey = "inter_level_interval";

        [SerializeField]
        [RemoteConfigKey(RemoteConfigValueType.Integer)]
        [Tooltip("Optional remote config key replacing the cooldown.")]
        private string interstitialCooldownSecondsKey = "inter_cooldown_seconds";

        [SerializeField]
        [Tooltip("Tutorial signal raised when a level attempt begins, with the level number as argument; empty sends none.")]
        private string tutorialLevelStartSignal = "level.start";

        [SerializeField]
        [Tooltip("Tutorial signal raised when a level attempt ends, with the result as argument; empty sends none.")]
        private string tutorialLevelEndSignal = "level.end";

        [SerializeField]
        [Tooltip("Stops a tutorial still running when the level ends, so it does not outlive the level.")]
        private bool stopTutorialOnLevelEnd = true;

        public ApplicationRoute Route => route;
        public ApplicationRoute ReturnRoute => returnRoute;

        /// <summary>The first won level whose next button returns home; 0 for none.</summary>
        public int ReturnHomeFromLevel => returnHomeFromLevel;

        /// <summary>The assigned return route, or the application's first route when none is assigned.</summary>
        public ApplicationRoute ResolveReturnRoute(ApplicationRoutingConfig routing)
        {
            if (returnRoute != null)
            {
                return returnRoute;
            }

            return routing?.InitialRoute
                ?? throw new InvalidOperationException("Gameplay has no return route and routing has no first route.");
        }
        public LevelModeCatalog ModeCatalog => modeCatalog;
        public string LevelAddress => levelAddress;
        public string PausePopupRoute => pausePopupRoute;
        public string LevelResultPopupRoute => levelResultPopupRoute;
        public LevelTransitionFade LevelTransition => levelTransition;
        public string GameplayInputMapId => gameplayInputMapId;
        public string ReturnToMenuActionId => returnToMenuActionId;

        internal LevelTutorialSettings Tutorial =>
            new LevelTutorialSettings(tutorialLevelStartSignal, tutorialLevelEndSignal, stopTutorialOnLevelEnd);

        internal LevelWinInterstitialSettings LevelWinInterstitial => new LevelWinInterstitialSettings(
            levelWinInterstitialPlacementId, interstitialFirstLevel, interstitialLevelInterval,
            interstitialCooldownSeconds, interstitialFirstLevelKey, interstitialLevelIntervalKey,
            interstitialCooldownSecondsKey, levelWinInterstitialTrackingPlacement, interstitialShowOnFirstDueWin);

        internal LevelWinDoubleSettings LevelWinDouble => new LevelWinDoubleSettings(levelWinDoublePlacementId,
            levelWinDoubleTrackingPlacement, levelWinDoubleFirstLevel, levelWinDoubleFirstLevelKey);

        public string LevelWinRewardPlacement => levelWinRewardPlacement ?? string.Empty;

        public void Validate()
        {
            RequireRoute(route, nameof(route));
            if (returnRoute != null)
            {
                returnRoute.Validate();
            }

            ValidateValue(levelAddress, nameof(levelAddress));
            ValidateValue(gameplayInputMapId, nameof(gameplayInputMapId));
            ValidateValue(returnToMenuActionId, nameof(returnToMenuActionId));
            ValidateValue(pausePopupRoute, nameof(pausePopupRoute));
            ValidateValue(levelResultPopupRoute, nameof(levelResultPopupRoute));

            if (string.Equals(pausePopupRoute, levelResultPopupRoute, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Gameplay pause and level result popup routes must be distinct.");
            }

            if (ReferenceEquals(route, returnRoute))
            {
                throw new InvalidOperationException(
                    "Gameplay and return routes must be distinct.");
            }
        }

        private static void RequireRoute(
            ApplicationRoute applicationRoute,
            string fieldName)
        {
            if (applicationRoute == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay route field '{fieldName}' is not assigned.");
            }

            applicationRoute.Validate();
        }

        private static void ValidateValue(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Gameplay field '{fieldName}' must contain a trimmed value.");
            }
        }
    }
}
