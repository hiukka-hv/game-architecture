using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiTextOutlineTests
    {
        private GameObject _gameObject;
        private TextMeshProUGUI _text;
        private TMP_FontAsset _otherFont;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Text", typeof(RectTransform));
            _text = _gameObject.AddComponent<TextMeshProUGUI>();
            _text.font = TMP_Settings.defaultFontAsset;
            _otherFont = TMP_FontAsset.CreateFontAsset(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
            Object.DestroyImmediate(_otherFont);
        }

        [Test]
        public void Refresh_AfterTheFontChanges_AppliesTheOutlineToTheNewMaterial()
        {
            var outline = _gameObject.AddComponent<UGuiTextOutline>();
            outline.Refresh();
            Assert.That(outline.Refresh(), Is.False, "Nothing changed since the last refresh.");

            _text.font = _otherFont;

            Assert.That(outline.Refresh(), Is.True);
            Assert.That(_text.fontSharedMaterial.GetFloat(ShaderUtilities.ID_OutlineWidth),
                Is.EqualTo(outline.Width).Within(0.0001f));
            Assert.That((Color32)_text.fontSharedMaterial.GetColor(ShaderUtilities.ID_OutlineColor),
                Is.EqualTo(outline.Color));
        }
    }
}
