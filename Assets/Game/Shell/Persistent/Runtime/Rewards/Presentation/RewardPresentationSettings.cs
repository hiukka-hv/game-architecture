using System;
using UnityArchitect.Platforms.Unity.Audio;
using UnityEngine;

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

        public string DefaultStyle => defaultStyle;

        public FlyRewardPresentationSettings Fly => fly;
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

        [Tooltip("Icon size in canvas units.")]
        public Vector2 iconSize = new Vector2(72f, 72f);

        [Tooltip("Canvas sorting order of the flying icons: above popups (from 100) and below the level transition " +
            "cover (1000), so icons never pass behind a popup's background.")]
        public int sortingOrder = 500;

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

        [Tooltip("Played as each icon lands; empty plays nothing.")]
        [AudioAddress] public string landSound;
    }
}
