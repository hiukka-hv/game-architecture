using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Keeps an outline on a TextMeshPro text. The outline lives in the text's material, which TextMeshPro resets
    /// whenever the font changes (a localized font for another language, for example), so it is applied again
    /// after every font or material change. Each outlined text gets its own material instance.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Text Outline")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class UGuiTextOutline : MonoBehaviour
    {
        [SerializeField]
        private Color32 color = new Color32(20, 40, 90, 255);

        [Tooltip("Outline thickness as a share of the glyph distance field, 0 to 1; 0.2 to 0.3 reads as a bold rim.")]
        [SerializeField, Range(0f, 1f)]
        private float width = 0.25f;

        private TMP_Text _text;
        private TMP_FontAsset _appliedFont;
        private Material _appliedMaterial;

        public Color32 Color => color;

        public float Width => width;

        /// <summary>Applies the outline again when the text's font or material changed since the last time.</summary>
        /// <returns>True when it applied the outline.</returns>
        public bool Refresh()
        {
            _text = _text != null ? _text : GetComponent<TMP_Text>();
            if (_text.font == _appliedFont && _appliedMaterial != null && _text.fontSharedMaterial == _appliedMaterial)
            {
                return false;
            }

            Material material = _text.fontMaterial;
            material.SetColor(ShaderUtilities.ID_OutlineColor, color);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            _text.UpdateMeshPadding();
            _appliedFont = _text.font;
            _appliedMaterial = _text.fontSharedMaterial;
            return true;
        }

        private void OnEnable()
        {
            _appliedFont = null;
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
        }
    }
}
