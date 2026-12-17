using System;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiTextStyleTests
    {
        private GameObject _gameObject;
        private TextMeshProUGUI _text;
        private TMP_FontAsset _first;
        private TMP_FontAsset _second;
        private Material _firstPreset;
        private Material _secondPreset;
        private UGuiTextStyle _style;

        [SetUp]
        public void SetUp()
        {
            _first = Object.Instantiate(TMP_Settings.defaultFontAsset);
            _second = Object.Instantiate(TMP_Settings.defaultFontAsset);
            _first.name = "First";
            _second.name = "Second";
            _firstPreset = Preset(_first);
            _secondPreset = Preset(_second);
            _style = ScriptableObject.CreateInstance<UGuiTextStyle>();
            _gameObject = new GameObject("Text", typeof(RectTransform));
            _text = _gameObject.AddComponent<TextMeshProUGUI>();
            _text.font = _first;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
            Object.DestroyImmediate(_style);
            Object.DestroyImmediate(_firstPreset);
            Object.DestroyImmediate(_secondPreset);
            // The copied fonts share the default font's atlas and material assets: destroying a copy would destroy
            // those assets too, so the copies are left to the domain reload.
        }

        [Test]
        public void Refresh_AfterTheFontChanges_UsesTheStylesPresetForTheNewFont()
        {
            SetEntries((_first, _firstPreset), (_second, _secondPreset));
            UGuiTextStyleBinding binding = Bind();
            binding.Refresh();
            Assert.That(_text.fontSharedMaterial, Is.SameAs(_firstPreset));

            _text.font = _second;

            Assert.That(binding.Refresh(), Is.True);
            Assert.That(_text.fontSharedMaterial, Is.SameAs(_secondPreset));
            Assert.That(binding.Refresh(), Is.False, "It already has the preset.");
        }

        [Test]
        public void Refresh_ForAFontTheStyleDoesNotList_KeepsTheTextsMaterial()
        {
            SetEntries((_first, _firstPreset));
            UGuiTextStyleBinding binding = Bind();
            _text.font = _second;
            Material own = _text.fontSharedMaterial;

            Assert.That(binding.Refresh(), Is.False);
            Assert.That(_text.fontSharedMaterial, Is.SameAs(own));
        }

        [Test]
        public void Refresh_OnAnotherCopyOfAListedFont_UsesThePresetOnThatCopysAtlas()
        {
            SetEntries((_first, _firstPreset));
            UGuiTextStyleBinding binding = Bind();
            var atlas = new Texture2D(8, 8);
            TMP_FontAsset twin = Object.Instantiate(TMP_Settings.defaultFontAsset);
            twin.name = _first.name;
            twin.atlasTextures = new[] { atlas };
            _text.font = twin;

            Assert.That(binding.Refresh(), Is.True);
            Material copy = _text.fontSharedMaterial;
            Assert.That(copy, Is.Not.SameAs(_firstPreset));
            Assert.That(copy.GetTexture(ShaderUtilities.ID_MainTex), Is.SameAs(atlas));
            Assert.That(copy.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(0.3f), "The preset's outline.");
            Assert.That(_style.MaterialFor(twin), Is.SameAs(copy), "One copy per preset and font.");
            Assert.That(binding.Refresh(), Is.False);

            Object.DestroyImmediate(_style);
            Assert.That(copy == null, Is.True, "The copy goes with the style.");
            _style = ScriptableObject.CreateInstance<UGuiTextStyle>();
            Object.DestroyImmediate(atlas);
        }

        [Test]
        public void Validate_WhenAPresetBelongsToAnotherFont_Throws()
        {
            var foreign = new Material(_firstPreset);
            var otherAtlas = new Texture2D(4, 4);
            foreign.SetTexture(ShaderUtilities.ID_MainTex, otherAtlas);
            SetEntries((_first, foreign));

            Assert.Throws<InvalidOperationException>(() => _style.Validate());
            Object.DestroyImmediate(foreign);
            Object.DestroyImmediate(otherAtlas);
        }

        private static Material Preset(TMP_FontAsset font)
        {
            var material = new Material(font.material);
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
            return material;
        }

        private void SetEntries(params (TMP_FontAsset Font, Material Material)[] entries)
        {
            var serialized = new UnityEditor.SerializedObject(_style);
            UnityEditor.SerializedProperty list = serialized.FindProperty("entries");
            list.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                UnityEditor.SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("font").objectReferenceValue = entries[i].Font;
                element.FindPropertyRelative("material").objectReferenceValue = entries[i].Material;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private UGuiTextStyleBinding Bind()
        {
            var binding = _gameObject.AddComponent<UGuiTextStyleBinding>();
            var serialized = new UnityEditor.SerializedObject(binding);
            serialized.FindProperty("style").objectReferenceValue = _style;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return binding;
        }
    }
}
