using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    /// <summary>
    /// Font coverage counts what a font can render: an empty dynamic font (as shipped in a package) covers the
    /// glyphs of its source font and nothing else.
    /// </summary>
    public sealed class LocalizationFontCoverageUtilityTests
    {
        private TMP_FontAsset _font;

        [SetUp]
        public void SetUp()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Font"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".ttf") || path.EndsWith(".otf"))
                {
                    _font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(path));
                    if (_font != null)
                    {
                        return;
                    }
                }
            }

            Assert.Ignore("The project has no .ttf or .otf font to build a dynamic TMP font from.");
        }

        [TearDown]
        public void TearDown()
        {
            if (_font != null)
            {
                Object.DestroyImmediate(_font);
            }
        }

        [Test]
        public void CanRender_WhenAnEmptyDynamicFontsSourceHasTheGlyph_IsTrue()
        {
            Assume.That(_font.characterTable.Count, Is.Zero);

            Assert.That(LocalizationFontCoverageUtility.CanRender(_font, "A"), Is.True);
        }

        [Test]
        public void CanRender_WhenTheSourceLacksTheGlyph_IsFalse()
        {
            Assert.That(LocalizationFontCoverageUtility.CanRender(_font, "\uE000"), Is.False);
        }
    }
}
