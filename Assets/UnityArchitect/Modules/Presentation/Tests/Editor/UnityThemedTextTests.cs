using System;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation.Tests
{
    public sealed class UnityThemedTextTests
    {
        private TMP_FontAsset _font;
        private GameObject _gameObject;
        private PresentationTheme _theme;
        private TextMeshProUGUI _text;
        private UnityThemedText _themedText;

        [SetUp]
        public void SetUp()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/" +
                "LiberationSans SDF.asset");
            Assert.That(_font, Is.Not.Null);
            _theme = ScriptableObject.CreateInstance<PresentationTheme>();
            _theme.name = "TestPresentationTheme";
            ConfigureTheme(_theme, _font);


            _gameObject = new GameObject(
                "ThemedText",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            _text = _gameObject.GetComponent<TextMeshProUGUI>();
            _themedText = _gameObject.AddComponent<UnityThemedText>();
            Configure(
                _themedText,
                _text,
                _theme,
                UiTypographyRole.Heading);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            UnityEngine.Object.DestroyImmediate(_theme);
        }

        [Test]
        public void ApplyTheme_WhenConfigured_AppliesSelectedStyle()
        {
            _themedText.ApplyTheme();

            Assert.That(_themedText.Target, Is.SameAs(_text));
            Assert.That(_themedText.Theme, Is.SameAs(_theme));
            Assert.That(
                _themedText.Role,
                Is.EqualTo(UiTypographyRole.Heading));
            Assert.That(_text.font, Is.SameAs(_font));
            Assert.That(_text.fontSize, Is.EqualTo(42f));
            Assert.That(_text.fontStyle, Is.EqualTo(FontStyles.Bold));
            Assert.That(_text.color, Is.EqualTo(Color.cyan));
        }

        [Test]
        public void ApplyTheme_WhenThemeIsMissing_ThrowsActionableError()
        {
            Configure(
                _themedText,
                _text,
                null,
                UiTypographyRole.Heading);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_themedText.ApplyTheme);

            Assert.That(
                exception.Message,
                Does.Contain("requires a Presentation Theme"));
        }

        [Test]
        public void ApplyTheme_WhenRoleIsMissing_ThrowsActionableError()
        {
            Configure(
                _themedText,
                _text,
                _theme,
                UiTypographyRole.Caption);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_themedText.ApplyTheme);

            Assert.That(exception.Message, Does.Contain("does not define"));
        }

        private static void ConfigureTheme(
            PresentationTheme theme,
            TMP_FontAsset font)
        {
            SerializedObject serialized = new SerializedObject(theme);
            SerializedProperty entries =
                serialized.FindProperty("textStyles");
            entries.arraySize = 1;
            SerializedProperty entry =
                entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("role").enumValueIndex =
                (int)UiTypographyRole.Heading;
            entry.FindPropertyRelative("font").objectReferenceValue =
                font;
            entry.FindPropertyRelative("fontSize").floatValue = 42f;
            entry.FindPropertyRelative("fontStyle").intValue =
                (int)FontStyles.Bold;
            entry.FindPropertyRelative("color").colorValue = Color.cyan;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Configure(
            UnityThemedText component,
            TMP_Text target,
            PresentationTheme theme,
            UiTypographyRole role)
        {
            SerializedObject serialized =
                new SerializedObject(component);
            serialized.FindProperty("target").objectReferenceValue =
                target;
            serialized.FindProperty("theme").objectReferenceValue =
                theme;
            serialized.FindProperty("role").enumValueIndex =
                (int)role;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
