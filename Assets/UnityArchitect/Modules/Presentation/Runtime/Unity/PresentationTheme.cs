using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation
{
    [CreateAssetMenu(
        fileName = "PresentationTheme",
        menuName = "Unity Architect/Presentation/Theme")]
    public sealed class PresentationTheme : ScriptableObject
    {
        [SerializeField]
        private UiTextStyle[] textStyles = Array.Empty<UiTextStyle>();

        public int TextStyleCount => textStyles?.Length ?? 0;

        public bool TryGetTextStyle(
            UiTypographyRole role,
            out UiTextStyle style)
        {
            style = null;
            int matchIndex = -1;

            if (textStyles == null)
            {
                return false;
            }

            for (int index = 0; index < textStyles.Length; index++)
            {
                UiTextStyle candidate = textStyles[index];
                if (candidate == null || candidate.Role != role)
                {
                    continue;
                }

                if (style != null)
                {
                    throw new InvalidOperationException(
                        $"Presentation theme '{name}' contains typography " +
                        $"role '{role}' more than once.");
                }

                style = candidate;
                matchIndex = index;
            }

            if (style == null)
            {
                return false;
            }

            style.Validate(matchIndex);
            return true;
        }

        public void Validate()
        {
            if (textStyles == null || textStyles.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Presentation theme '{name}' requires at least one " +
                    "text style.");
            }

            HashSet<UiTypographyRole> roles =
                new HashSet<UiTypographyRole>();
            for (int index = 0; index < textStyles.Length; index++)
            {
                UiTextStyle style = textStyles[index]
                    ?? throw new InvalidOperationException(
                        $"Presentation theme '{name}' has a missing text " +
                        $"style at index {index}.");

                style.Validate(index);
                if (!roles.Add(style.Role))
                {
                    throw new InvalidOperationException(
                        $"Presentation theme '{name}' contains typography " +
                        $"role '{style.Role}' more than once.");
                }
            }
        }
    }
}
