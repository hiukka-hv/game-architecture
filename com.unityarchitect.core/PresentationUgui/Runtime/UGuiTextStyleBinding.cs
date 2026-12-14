using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Keeps a text on its <see cref="UGuiTextStyle"/>: whenever the font changes (a localized font for another
    /// language), the text gets the style's preset for the new font. Runs in the Editor too, so the look shows
    /// while editing.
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

        /// <summary>Gives the text its style's preset for the current font, when it does not have it yet.</summary>
        /// <returns>True when it changed the text's material.</returns>
        public bool Refresh()
        {
            _text = _text != null ? _text : GetComponent<TMP_Text>();
            Material preset = style != null ? style.MaterialFor(_text.font) : null;
            if (preset == null || _text.fontSharedMaterial == preset)
            {
                return false;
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
