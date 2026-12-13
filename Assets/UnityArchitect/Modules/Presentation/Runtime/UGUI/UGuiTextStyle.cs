using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// One look for text (an outline color, a glow) as a TextMeshPro material preset per font. A localized font swap
    /// resets a text's material to the font's default, so <see cref="UGuiTextStyleBinding"/> picks this style's preset
    /// for whichever font the text has. Texts that share a style share its materials.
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

        public IReadOnlyList<Entry> Entries => entries;

        /// <returns>The preset for <paramref name="font"/>, or null when the style has none for it.</returns>
        public Material MaterialFor(TMP_FontAsset font)
        {
            if (font == null)
            {
                return null;
            }

            foreach (Entry entry in entries)
            {
                if (entry != null && entry.font == font)
                {
                    return entry.material;
                }
            }

            return null;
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
