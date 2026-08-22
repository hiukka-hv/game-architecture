using System;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation
{
    [AddComponentMenu("Unity Architect/Presentation/Themed Text")]
    [DisallowMultipleComponent]
    public sealed class UnityThemedText : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text target;

        [SerializeField]
        private PresentationTheme theme;

        [SerializeField]
        private UiTypographyRole role = UiTypographyRole.Body;

        public TMP_Text Target => target;

        public PresentationTheme Theme => theme;

        public UiTypographyRole Role => role;

        public void ApplyTheme()
        {
            if (target == null)
            {
                throw new InvalidOperationException(
                    $"Themed text '{name}' requires a TMP text target.");
            }

            if (theme == null)
            {
                throw new InvalidOperationException(
                    $"Themed text '{name}' requires a Presentation Theme.");
            }

            if (!theme.TryGetTextStyle(role, out UiTextStyle style))
            {
                throw new InvalidOperationException(
                    $"Presentation theme '{theme.name}' does not define " +
                    $"typography role '{role}' for themed text '{name}'.");
            }

            style.ApplyTo(target);
        }

        private void Reset()
        {
            target = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            if (target != null && theme != null)
            {
                ApplyTheme();
            }
        }
    }
}
