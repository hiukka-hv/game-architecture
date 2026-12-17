using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// One look for text: an outline color or glow as a TextMeshPro material preset per font, and optionally the
    /// face color and the font size range from the mockup. A localized font swap resets a text's material to the
    /// font's default, so <see cref="UGuiTextStyleBinding"/> picks this style's preset for whichever font the text
    /// has. Texts that share a style share its materials, color and sizes. A build can hold two copies of one font
    /// (one in Resources, one in an Addressables bundle): a text on the other copy gets a runtime copy of the preset
    /// drawn from that copy's atlas, kept until the style unloads. Main thread only.
    /// </summary>
    [CreateAssetMenu(menuName = "Unity Architect/Presentation/Text Style", fileName = "TextStyle")]
    public sealed class UGuiTextStyle : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public TMP_FontAsset font;

            [Tooltip("A material preset made from this font (TMP: Create > Material Preset).")]
            public Material material;
        }

        [SerializeField]
        private List<Entry> entries = new List<Entry>();

        [SerializeField]
        [Tooltip("Gives the text the face color below.")]
        private bool setColor;

        [SerializeField]
        private Color color = Color.white;

        [SerializeField, Min(0f)]
        [Tooltip("The mockup's font size; 0 keeps the text's own size. With a minimum, the text auto sizes between them.")]
        private float fontSize;

        [SerializeField, Min(0f)]
        [Tooltip("The smallest size auto size may use; 0 turns auto size off.")]
        private float fontSizeMin;

        [NonSerialized]
        private readonly Dictionary<(Material, TMP_FontAsset), Material> _copies =
            new Dictionary<(Material, TMP_FontAsset), Material>();

        public IReadOnlyList<Entry> Entries => entries;
        public bool SetsColor => setColor;
        public Color Color => color;
        public float FontSize => fontSize;
        public float FontSizeMin => fontSizeMin;

        /// <summary>Gives <paramref name="text"/> this style's color and sizes, where the style sets them.</summary>
        /// <returns>True when it changed the text.</returns>
        public bool ApplyLook(TMP_Text text)
        {
            bool changed = false;
            if (setColor && text.color != color)
            {
                text.color = color;
                changed = true;
            }

            if (fontSize <= 0f)
            {
                return changed;
            }

            bool auto = fontSizeMin > 0f;
            if (text.enableAutoSizing != auto)
            {
                text.enableAutoSizing = auto;
                changed = true;
            }

            if (auto && (text.fontSizeMax != fontSize || text.fontSizeMin != fontSizeMin))
            {
                text.fontSizeMax = fontSize;
                text.fontSizeMin = fontSizeMin;
                changed = true;
            }
            else if (!auto && text.fontSize != fontSize)
            {
                text.fontSize = fontSize;
                changed = true;
            }

            return changed;
        }

        /// <returns>
        /// The preset for <paramref name="font"/>; for another copy of a listed font (same name), the preset on that
        /// copy's atlas; null when the style has none for it.
        /// </returns>
        public Material MaterialFor(TMP_FontAsset font)
        {
            if (font == null)
            {
                return null;
            }

            Entry sameName = null;
            foreach (Entry entry in entries)
            {
                if (entry == null || entry.font == null)
                {
                    continue;
                }

                if (entry.font == font)
                {
                    return entry.material;
                }

                if (sameName == null && entry.font.name == font.name)
                {
                    sameName = entry;
                }
            }

            return sameName?.material == null ? null : PresetOn(sameName.material, font);
        }

        // The preset drawn from this font copy's atlas: the listed copy's atlas is another texture, empty in a build
        // when the font fills its atlas at runtime.
        private Material PresetOn(Material preset, TMP_FontAsset font)
        {
            Texture2D atlas = font.atlasTexture;
            if (atlas == null || preset.GetTexture(ShaderUtilities.ID_MainTex) == atlas)
            {
                return preset;
            }

            if (_copies.TryGetValue((preset, font), out Material copy) && copy != null)
            {
                return copy;
            }

            copy = new Material(preset) { name = $"{preset.name} ({font.name})", hideFlags = HideFlags.DontSave };
            copy.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            copy.SetFloat(ShaderUtilities.ID_TextureWidth, atlas.width);
            copy.SetFloat(ShaderUtilities.ID_TextureHeight, atlas.height);
            _copies[(preset, font)] = copy;
            return copy;
        }

        private void OnDisable()
        {
            foreach (Material copy in _copies.Values)
            {
                if (copy != null)
                {
                    DestroyImmediate(copy);
                }
            }

            _copies.Clear();
        }

        /// <summary>Throws when an entry is incomplete, a font is listed twice or a preset belongs to another font.</summary>
        public void Validate()
        {
            var seen = new HashSet<TMP_FontAsset>();
            foreach (Entry entry in entries)
            {
                if (entry == null || entry.font == null || entry.material == null)
                {
                    throw new InvalidOperationException($"Text style '{name}' has an entry without a font or material.");
                }

                if (!seen.Add(entry.font))
                {
                    throw new InvalidOperationException($"Text style '{name}' lists font '{entry.font.name}' twice.");
                }

                if (entry.material.GetTexture(ShaderUtilities.ID_MainTex) != entry.font.atlasTexture)
                {
                    throw new InvalidOperationException(
                        $"Text style '{name}': material '{entry.material.name}' is not a preset of font '{entry.font.name}'.");
                }
            }
        }
    }
}
