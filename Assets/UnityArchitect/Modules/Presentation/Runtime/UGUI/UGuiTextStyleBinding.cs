using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Keeps a text on its <see cref="UGuiTextStyle"/>: the style's color and sizes, and whenever the font changes
    /// (a localized font for another language) the style's preset for the new font. Runs in the Editor too, so the
    /// look shows while editing.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Text Style Binding")]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class UGuiTextStyleBinding : MonoBehaviour
    {
        [SerializeField]
        private UGuiTextStyle style;

        private TMP_Text _text;

        public UGuiTextStyle Style => style;

        /// <summary>Gives the text its style's look and preset for the current font, where it differs.</summary>
        /// <returns>True when it changed the text.</returns>
        public bool Refresh()
        {
            _text = _text != null ? _text : GetComponent<TMP_Text>();
            if (style == null)
            {
                return false;
            }

            bool changed = style.ApplyLook(_text);
            Material preset = style.MaterialFor(_text.font);
            if (preset == null || _text.fontSharedMaterial == preset)
            {
                return changed;
            }

            _text.fontSharedMaterial = preset;
            return true;
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
        }
    }
}
