using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Rewards
{
    /// <summary>How rewards are shown arriving; part of <see cref="RewardsConfig"/>.</summary>
    [Serializable]
    public sealed class RewardPresentationSettings
    {
        [Tooltip("The style a request without its own uses.")]
        [SerializeField, RewardPresentationStyleId]
        private string defaultStyle = FlyRewardPresentationStyle.StyleId;

        [SerializeField]
        private FlyRewardPresentationSettings fly = new FlyRewardPresentationSettings();

        [Tooltip("Per reward kind, such as coin or a booster: its own style, icon prefab, sounds and icon count. " +
            "An empty field keeps the Fly default.")]
        [SerializeField]
        private List<RewardKindPresentation> kinds = new List<RewardKindPresentation>();

        public string DefaultStyle => defaultStyle;

        public FlyRewardPresentationSettings Fly => fly;

        public IReadOnlyList<RewardKindPresentation> Kinds => kinds;

        /// <summary>The kind's own settings; null when it has none.</summary>
        public RewardKindPresentation KindOf(string kind) =>
            kinds?.FirstOrDefault(entry => entry != null && entry.kind == kind);

        /// <summary>The style for a kind: the request's, else the kind's, else the default.</summary>
        public string StyleOf(string kind, string requested)
        {
            if (!string.IsNullOrEmpty(requested))
            {
                return requested;
            }

            string own = KindOf(kind)?.style;
            return string.IsNullOrEmpty(own) ? defaultStyle : own;
        }

        /// <summary>The fly look of a kind: the request's override, else the kind's, else the Fly default.</summary>
        public RewardFlyLook FlyLookOf(string kind, RewardFlyOverride requested)
        {
            RewardFlyOverride own = KindOf(kind)?.fly;
            return new RewardFlyLook(
                Pick(requested?.iconPrefab, own?.iconPrefab, fly.iconPrefab),
                Pick(requested?.startSound, own?.startSound, fly.startSound),
                Pick(requested?.launchSound, own?.launchSound, fly.launchSound),
                Pick(requested?.landSound, own?.landSound, fly.landSound),
                Pick(requested?.amountPerIcon ?? 0, own?.amountPerIcon ?? 0, fly.amountPerIcon),
                (int)Pick(requested?.maxIcons ?? 0, own?.maxIcons ?? 0, fly.maxIcons));
        }

        private static Image Pick(Image requested, Image own, Image fallback) =>
            requested != null ? requested : own != null ? own : fallback;

        private static string Pick(string requested, string own, string fallback) =>
            !string.IsNullOrEmpty(requested) ? requested : !string.IsNullOrEmpty(own) ? own : fallback;

        private static long Pick(long requested, long own, long fallback) =>
            requested > 0 ? requested : own > 0 ? own : fallback;
    }

    /// <summary>One reward kind's presentation; every empty field keeps the default.</summary>
    [Serializable]
    public sealed class RewardKindPresentation
    {
        [Tooltip("The reward kind, such as coin or booster_shuffle.")]
        [RewardKind] public string kind = string.Empty;

        [Tooltip("This kind's style; empty uses the default style.")]
        [RewardPresentationStyleId] public string style = string.Empty;

        public RewardFlyOverride fly = new RewardFlyOverride();
    }

    /// <summary>
    /// Changes the fly look for one kind (in the Rewards config) or one presentation (on a request or a claim
    /// button). An empty prefab or sound and a zero count keep the value underneath.
    /// </summary>
    [Serializable]
    public sealed class RewardFlyOverride
    {
        [Tooltip("The flying icon; its Image takes the kind's sprite. Empty keeps the default prefab.")]
        public Image iconPrefab;

        [Tooltip("Played once when the icons start.")]
        [AudioAddress] public string startSound;

        [Tooltip("Played as each icon leaves for the target.")]
        [AudioAddress] public string launchSound;

        [Tooltip("Played as each icon lands.")]
        [AudioAddress] public string landSound;

        [Tooltip("Reward amount per icon; 0 keeps the default.")]
        [Min(0)] public long amountPerIcon;

        [Tooltip("Most icons for one reward; 0 keeps the default.")]
        [Min(0)] public int maxIcons;
    }

    /// <summary>The fly look one presentation plays with, after every override is applied.</summary>
    public readonly struct RewardFlyLook
    {
        public RewardFlyLook(Image iconPrefab, string startSound, string launchSound, string landSound,
            long amountPerIcon, int maxIcons)
        {
            IconPrefab = iconPrefab;
            StartSound = startSound;
            LaunchSound = launchSound;
            LandSound = landSound;
            AmountPerIcon = amountPerIcon;
            MaxIcons = maxIcons;
        }

        public Image IconPrefab { get; }
        public string StartSound { get; }
        public string LaunchSound { get; }
        public string LandSound { get; }
        public long AmountPerIcon { get; }
        public int MaxIcons { get; }
    }

    /// <summary>The fly style: icons burst out of the origin, then fly into the target one after another.</summary>
    [Serializable]
    public sealed class FlyRewardPresentationSettings
    {
        [Tooltip("Icons for the smallest reward.")]
        [Min(1)] public int minIcons = 3;

        [Tooltip("Icons for the largest reward; more would only crowd the screen.")]
        [Min(1)] public int maxIcons = 10;

        [Tooltip("Reward amount per icon between the minimum and the maximum, e.g. 10 coins per icon.")]
        [Min(1)] public long amountPerIcon = 10;

        [Tooltip("The flying icon: its Image takes the reward kind's sprite. Its own Canvas sorts it above popups " +
            "(from 100) and below the level transition cover (1000); size and look come from the prefab.")]
        public Image iconPrefab;

        [Tooltip("How far icons burst around the origin, in canvas units.")]
        [Min(0f)] public float spread = 140f;

        [Min(0f)] public float burstSeconds = 0.3f;

        [Tooltip("Delay between two icons leaving.")]
        [Min(0f)] public float staggerSeconds = 0.05f;

        [Min(0.01f)] public float flySeconds = 0.55f;

        [Tooltip("Burst motion over time: fast out, slow in.")]
        public AnimationCurve burstCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2.5f), new Keyframe(1f, 1f));

        [Tooltip("Flight over time: slow start, fast into the target.")]
        public AnimationCurve flyCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f, 2.2f, 0f));

        [Tooltip("The target's scale when an icon lands; 1 turns the punch off.")]
        [Min(1f)] public float punchScale = 1.15f;

        [Min(0.01f)] public float punchSeconds = 0.12f;

        [Tooltip("Played once when the icons start; empty plays nothing.")]
        [AudioAddress] public string startSound;

        [Tooltip("Played as each icon leaves for the target; empty plays nothing.")]
        [AudioAddress] public string launchSound;

        [Tooltip("Played as each icon lands; empty plays nothing.")]
        [AudioAddress] public string landSound;
    }
}
