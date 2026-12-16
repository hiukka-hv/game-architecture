using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEngine;

namespace Game.Tracking
{
    /// <summary>
    /// What a game's tracking may say: the placements of each <see cref="TrackingPlacementKind"/> (picked with
    /// <see cref="TrackingPlacementAttribute"/>), how reward kinds map to <c>resource_type</c> and
    /// <c>resource_name</c> (by prefix, or one kind at a time), which <c>reason</c> each reward source is reported as, and which popups are the game's
    /// features (other popups send no feature events). A game supplies its own copy
    /// through its feature set's Configs, or subclasses it to add its own settings. Read-only at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Tracking Config", fileName = "TrackingConfig")]
    public class TrackingConfig : ScriptableObject
    {
        public const string CurrencyType = "currency";
        public const string ItemType = "item";

        [SerializeField, Tooltip("The placements each kind of event may report.")]
        private List<PlacementGroup> placements = new List<PlacementGroup>
        {
            new PlacementGroup(TrackingPlacementKind.Iap, "shop"),
            new PlacementGroup(TrackingPlacementKind.Loading, "app_open"),
        };

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Loading),
         Tooltip("Placement of the start-up loading_start and loading_finish.")]
        private string startupLoadingPlacement = "app_open";

        [SerializeField, Tooltip("Reward kinds that are not currencies or items, such as boosters, by id prefix.")]
        private List<ResourceTypeRule> resourceTypes = new List<ResourceTypeRule>();

        [SerializeField, Tooltip("The resource_name of single reward kinds, such as booster_complete_order reported " +
            "as grip. A named kind that is not a currency also reports its balance as balance_<name>_n.")]
        private List<ResourceNameRule> resourceNames = new List<ResourceNameRule>();

        [SerializeField, Tooltip("The reason resource_earn reports for each reward source; others pass through.")]
        private List<ReasonRule> earnReasons = new List<ReasonRule>
        {
            new ReasonRule(RewardSource.LevelWin, "reward"),
            new ReasonRule(RewardSource.Mission, "reward"),
            new ReasonRule(RewardSource.Gift, "reward"),
            new ReasonRule(RewardSource.RewardedAd, "watch_ads"),
            new ReasonRule(RewardSource.Purchase, "purchase"),
        };

        [SerializeField, Tooltip("The game's features: the popup route each opens with and its feature_name. " +
            "Popups not listed here, such as win or pause, are not features.")]
        private List<FeatureRule> features = new List<FeatureRule>();

        public string StartupLoadingPlacement => startupLoadingPlacement ?? string.Empty;

        /// <summary>The placements listed for <paramref name="kind"/>, in order.</summary>
        public string[] PlacementsOf(TrackingPlacementKind kind) => placements
            .Where(group => group != null && group.Kind == kind)
            .SelectMany(group => group.Placements)
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        /// <summary>The <c>resource_type</c> and <c>resource_name</c> of a reward kind.</summary>
        public (string Type, string Name) DescribeResource(string kind, bool isCurrency)
        {
            kind = kind ?? string.Empty;
            if (isCurrency)
            {
                return (CurrencyType, kind);
            }

            string named = ResourceNameOf(kind);
            ResourceTypeRule rule = resourceTypes.FirstOrDefault(candidate => candidate != null &&
                !string.IsNullOrEmpty(candidate.Prefix) && kind.StartsWith(candidate.Prefix, StringComparison.Ordinal));
            if (rule == null)
            {
                return (ItemType, named ?? kind);
            }

            return (rule.Type, named ?? (rule.StripPrefix ? kind.Substring(rule.Prefix.Length) : kind));
        }

        /// <summary>The <c>resource_name</c> a rule gives <paramref name="kind"/>, or null when none names it.</summary>
        public string ResourceNameOf(string kind) =>
            resourceNames.FirstOrDefault(rule => rule != null && rule.Kind == kind)?.Name;

        /// <summary>The <c>reason</c> of a reward source: its rule's reason, or the source itself.</summary>
        public string EarnReason(string source) =>
            earnReasons.FirstOrDefault(rule => rule != null && rule.Source == source)?.Reason ?? source ?? string.Empty;

        /// <summary>The <c>feature_name</c> of a popup route, or null when the route is not a feature.</summary>
        public string FeatureOf(string popupRoute) =>
            features.FirstOrDefault(rule => rule != null && rule.Route == popupRoute)?.Name;

        /// <summary>Throws when a list holds an empty or duplicated entry.</summary>
        public virtual void Validate()
        {
            foreach (TrackingPlacementKind kind in Enum.GetValues(typeof(TrackingPlacementKind)))
            {
                List<string> ids = placements.Where(group => group != null && group.Kind == kind)
                    .SelectMany(group => group.Placements).ToList();
                Require(ids.All(id => !string.IsNullOrWhiteSpace(id)), $"{kind} has an empty placement.");
                Require(ids.Distinct(StringComparer.Ordinal).Count() == ids.Count, $"{kind} lists a placement twice.");
            }

            Require(resourceTypes.All(rule => rule != null && !string.IsNullOrEmpty(rule.Prefix) &&
                !string.IsNullOrEmpty(rule.Type)), "A resource type rule needs a prefix and a type.");
            Require(resourceNames.All(rule => rule != null && !string.IsNullOrEmpty(rule.Kind) &&
                !string.IsNullOrEmpty(rule.Name)), "A resource name rule needs a kind and a name.");
            Require(resourceNames.Select(rule => rule.Kind).Distinct().Count() == resourceNames.Count,
                "A resource name rule repeats a kind.");
            Require(earnReasons.All(rule => rule != null && !string.IsNullOrEmpty(rule.Source) &&
                !string.IsNullOrEmpty(rule.Reason)), "An earn reason rule needs a source and a reason.");
            Require(earnReasons.Select(rule => rule.Source).Distinct().Count() == earnReasons.Count,
                "An earn reason rule repeats a source.");
            Require(features.All(rule => rule != null && !string.IsNullOrEmpty(rule.Route) &&
                !string.IsNullOrEmpty(rule.Name)), "A feature needs a popup route and a name.");
            Require(features.Select(rule => rule.Route).Distinct().Count() == features.Count,
                "A popup route is listed as two features.");
        }

        private void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException($"Tracking Config '{name}': {message}");
            }
        }

        [Serializable]
        public sealed class PlacementGroup
        {
            [SerializeField] private TrackingPlacementKind kind;
            [SerializeField] private List<string> placements = new List<string>();

            public PlacementGroup(TrackingPlacementKind kind, params string[] placements)
            {
                this.kind = kind;
                this.placements = new List<string>(placements);
            }

            public TrackingPlacementKind Kind => kind;
            public IReadOnlyList<string> Placements => placements ?? (IReadOnlyList<string>)Array.Empty<string>();
        }

        [Serializable]
        public sealed class ResourceTypeRule
        {
            [SerializeField, Tooltip("Reward kinds starting with this, for example booster_.")]
            private string prefix;

            [SerializeField, Tooltip("The resource_type they report, for example booster.")]
            private string type;

            [SerializeField, Tooltip("Report resource_name without the prefix: booster_shuffle becomes shuffle.")]
            private bool stripPrefix = true;

            public ResourceTypeRule(string prefix, string type, bool stripPrefix = true)
            {
                this.prefix = prefix;
                this.type = type;
                this.stripPrefix = stripPrefix;
            }

            public string Prefix => prefix;
            public string Type => type;
            public bool StripPrefix => stripPrefix;
        }

        [Serializable]
        public sealed class ResourceNameRule
        {
            [SerializeField, Tooltip("The reward kind, for example booster_complete_order.")]
            private string kind;

            [SerializeField, Tooltip("The resource_name it reports, for example grip.")]
            private string name;

            public ResourceNameRule(string kind, string name)
            {
                this.kind = kind;
                this.name = name;
            }

            public string Kind => kind;
            public string Name => name;
        }

        [Serializable]
        public sealed class ReasonRule
        {
            [SerializeField] private string source;
            [SerializeField] private string reason;

            public ReasonRule(string source, string reason)
            {
                this.source = source;
                this.reason = reason;
            }

            public string Source => source;
            public string Reason => reason;
        }

        [Serializable]
        public sealed class FeatureRule
        {
            [SerializeField, PopupRoute, Tooltip("The popup the feature opens in.")]
            private string route;

            [SerializeField, Tooltip("The feature_name it reports, for example daily_reward.")]
            private string name;

            public FeatureRule(string route, string name)
            {
                this.route = route;
                this.name = name;
            }

            public string Route => route;
            public string Name => name;
        }
    }
}
