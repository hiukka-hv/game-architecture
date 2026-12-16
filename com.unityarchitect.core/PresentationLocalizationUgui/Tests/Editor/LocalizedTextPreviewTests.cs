using System;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization.Editor;

namespace UnityArchitect.Platforms.Unity.Localization.Tests
{
    public sealed class LocalizedTextPreviewTests
    {
        private GameObject _root;
        private TextMeshProUGUI _target;
        private UnityLocalizedText _text;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LocalizedTextPreview");
            _target = _root.AddComponent<TextMeshProUGUI>();
            _target.text = "Text";
            _text = _root.AddComponent<UnityLocalizedText>();
            SerializedObject serialized = new SerializedObject(_text);
            serialized.FindProperty("target").objectReferenceValue = _target;
            serialized.FindProperty("localizationKey").stringValue = "ui.preview.title";
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
        }

        [Test]
        public void Apply_WhenKeyHasFallback_WritesFallbackIntoText()
        {
            bool changed = LocalizedTextPreview.Apply(_text, Lookup("Play"));

            Assert.That(changed, Is.True);
            Assert.That(_target.text, Is.EqualTo("Play"));
            Assert.That(LocalizedTextPreview.Apply(_text, Lookup("Play")), Is.False);
        }

        [Test]
        public void Apply_WhenKeyIsMissing_KeepsCurrentText()
        {
            bool changed = LocalizedTextPreview.Apply(_text, _ => string.Empty);

            Assert.That(changed, Is.False);
            Assert.That(_target.text, Is.EqualTo("Text"));
        }

        [Test]
        public void Apply_WhenKeyIsEmpty_KeepsCurrentText()
        {
            _text.SetLiteralText("Literal");

            Assert.That(LocalizedTextPreview.Apply(_text, Lookup("Play")), Is.False);
            Assert.That(_target.text, Is.EqualTo("Literal"));
        }

        [Test]
        public void HaveSameValues_DetectsChangedAddedAndRemovedKeys()
        {
            var current = new Dictionary<string, string> { ["a"] = "Play" };

            Assert.That(LocalizedTextPreview.HaveSameValues(current,
                new Dictionary<string, string> { ["a"] = "Play" }), Is.True);
            Assert.That(LocalizedTextPreview.HaveSameValues(current,
                new Dictionary<string, string> { ["a"] = "Play Now" }), Is.False);
            Assert.That(LocalizedTextPreview.HaveSameValues(current,
                new Dictionary<string, string> { ["a"] = "Play", ["b"] = "Shop" }), Is.False);
            Assert.That(LocalizedTextPreview.HaveSameValues(current, new Dictionary<string, string>()), Is.False);
        }

        private static Func<string, string> Lookup(string value)
        {
            return key => key == "ui.preview.title" ? value : string.Empty;
        }
    }
}
