using System;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation
{
    [Serializable]
    public sealed class UiTextStyle
    {
        [SerializeField]
        private UiTypographyRole role;

        [SerializeField]
        private TMP_FontAsset font;

        [Min(1f)]
        [SerializeField]
        private float fontSize = 36f;

        [SerializeField]
        private FontStyles fontStyle = FontStyles.Normal;

        [SerializeField]
        private Color color = Color.white;

        public UiTypographyRole Role => role;

        public TMP_FontAsset Font => font;

        public float FontSize => fontSize;

        public FontStyles FontStyle => fontStyle;

        public Color Color => color;

        internal void ApplyTo(TMP_Text target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.font = font;
            target.fontSize = fontSize;
            target.fontStyle = fontStyle;
            target.color = color;
        }

        internal void Validate(int index)
        {
            if (font == null)
            {
                throw new InvalidOperationException(
                    $"Presentation text style at index {index} requires " +
                    "a TMP font asset.");
            }

            if (float.IsNaN(fontSize) ||
                float.IsInfinity(fontSize) ||
                fontSize <= 0f)
            {
                throw new InvalidOperationException(
                    $"Presentation text style at index {index} requires " +
                    "a positive finite font size.");
            }
        }
    }
}
