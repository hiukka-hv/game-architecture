using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// The values of a popup transition. A game shares one set through <see cref="PopupTransitionConfig"/>; a popup
    /// replaces single fields through <see cref="PopupTransitionOverrides"/>. Immutable value.
    /// </summary>
    [Serializable]
    public struct PopupTransitionSettings
    {
        [SerializeField, Tooltip("Fade: the whole popup fades. Pop: the backdrop fades and the panel grows and settles.")]
        private PopupTransitionStyle style;

        [SerializeField, Min(0f), Tooltip("Seconds the panel takes to appear.")]
        private float enterDuration;

        [SerializeField, Min(0f), Tooltip("Seconds the popup takes to leave.")]
        private float exitDuration;

        [SerializeField, Min(0f), Tooltip("Seconds the backdrop takes to fade in.")]
        private float fadeDuration;

        [SerializeField, Min(0.01f), Tooltip("Pop: panel scale when it starts to appear.")]
        private float startScale;

        [SerializeField, Min(0f), Tooltip("Pop: how far the panel grows past its size before it settles; 0 is none.")]
        private float overshoot;

        [SerializeField, Min(0.01f), Tooltip("Pop: panel scale when it has left.")]
        private float exitScale;

        public PopupTransitionSettings(PopupTransitionStyle style, float enterDuration, float exitDuration,
            float fadeDuration, float startScale, float overshoot, float exitScale)
        {
            this.style = style;
            this.enterDuration = enterDuration;
            this.exitDuration = exitDuration;
            this.fadeDuration = fadeDuration;
            this.startScale = startScale;
            this.overshoot = overshoot;
            this.exitScale = exitScale;
        }

        /// <summary>A short fade, used when the game supplies no <see cref="PopupTransitionConfig"/>.</summary>
        public static PopupTransitionSettings Default =>
            new PopupTransitionSettings(PopupTransitionStyle.Fade, 0.2f, 0.15f, 0.2f, 0.8f, 1.7f, 0.9f);

        public PopupTransitionStyle Style => style;
        public float EnterDuration => enterDuration;
        public float ExitDuration => exitDuration;
        public float FadeDuration => fadeDuration;
        public float StartScale => startScale;
        public float Overshoot => overshoot;
        public float ExitScale => exitScale;

        internal PopupTransitionSettings With(PopupTransitionStyle? newStyle = null, float? enter = null,
            float? exit = null, float? fade = null, float? start = null, float? over = null, float? end = null) =>
            new PopupTransitionSettings(newStyle ?? style, enter ?? enterDuration, exit ?? exitDuration,
                fade ?? fadeDuration, start ?? startScale, over ?? overshoot, end ?? exitScale);

        /// <summary>Throws when a value cannot animate: a negative or non-finite time or a scale at or below zero.</summary>
        public void Validate(string owner)
        {
            if (!Enum.IsDefined(typeof(PopupTransitionStyle), style))
            {
                throw new InvalidOperationException($"{owner}: unknown popup transition style '{style}'.");
            }

            RequireAtLeast(enterDuration, 0f, nameof(enterDuration), owner);
            RequireAtLeast(exitDuration, 0f, nameof(exitDuration), owner);
            RequireAtLeast(fadeDuration, 0f, nameof(fadeDuration), owner);
            RequireAtLeast(overshoot, 0f, nameof(overshoot), owner);
            RequireAbove(startScale, nameof(startScale), owner);
            RequireAbove(exitScale, nameof(exitScale), owner);
        }

        /// <summary>Panel scale while appearing, at progress 0 to 1: grows past 1 by the overshoot, then settles.</summary>
        public float EnterScaleAt(float progress)
        {
            float t = Mathf.Clamp01(progress) - 1f;
            float eased = 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
            return startScale + (1f - startScale) * eased;
        }

        /// <summary>Panel scale while leaving, at progress 0 to 1: speeds up towards the exit scale.</summary>
        public float ExitScaleAt(float progress)
        {
            float t = Mathf.Clamp01(progress);
            return 1f + (exitScale - 1f) * t * t;
        }

        private static void RequireAtLeast(float value, float minimum, string field, string owner)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < minimum)
            {
                throw new InvalidOperationException($"{owner}: popup transition '{field}' must be finite and at least {minimum}.");
            }
        }

        private static void RequireAbove(float value, string field, string owner)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                throw new InvalidOperationException($"{owner}: popup transition '{field}' must be finite and above 0.");
            }
        }
    }
}
