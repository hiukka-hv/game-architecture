using System;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation.Tests
{
    public sealed class PresentationThemeTests
    {
        private TMP_FontAsset _font;
        private PresentationTheme _theme;

        [SetUp]
        public void SetUp()
        {
            _font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            _theme = ScriptableObject.CreateInstance<PresentationTheme>();
            _theme.name = "TestPresentationTheme";
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_theme);
            UnityEngine.Object.DestroyImmediate(_font);
        }

        [Test]
        public void Validate_WhenStyleIsComplete_AcceptsAndExposesRole()
        {
            Color color = new Color(0.2f, 0.4f, 0.6f, 1f);
            ConfigureStyles(
                _theme,
                new StyleInput(
                    UiTypographyRole.Body,
                    _font,
                    28f,
                    FontStyles.Bold,
                    color));

            _theme.Validate();
            bool found = _theme.TryGetTextStyle(
                UiTypographyRole.Body,
                out UiTextStyle style);

            Assert.That(found, Is.True);
            Assert.That(_theme.TextStyleCount, Is.EqualTo(1));
            Assert.That(style.Role, Is.EqualTo(UiTypographyRole.Body));
            Assert.That(style.Font, Is.SameAs(_font));
            Assert.That(style.FontSize, Is.EqualTo(28f));
            Assert.That(style.FontStyle, Is.EqualTo(FontStyles.Bold));
            Assert.That(style.Color, Is.EqualTo(color));
        }

        [Test]
        public void Validate_WhenStylesAreEmpty_ThrowsActionableError()
        {
            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_theme.Validate);

            Assert.That(
                exception.Message,
                Does.Contain("at least one text style"));
        }

        [Test]
        public void Validate_WhenFontIsMissing_ThrowsActionableError()
        {
            ConfigureStyles(
                _theme,
                new StyleInput(
                    UiTypographyRole.Body,
                    null,
                    28f,
                    FontStyles.Normal,
                    Color.white));

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_theme.Validate);

            Assert.That(exception.Message, Does.Contain("TMP font asset"));
        }

        [Test]
        public void Validate_WhenRoleIsDuplicated_ThrowsActionableError()
        {
            ConfigureStyles(
                _theme,
                new StyleInput(
                    UiTypographyRole.Label,
                    _font,
                    24f,
                    FontStyles.Normal,
                    Color.white),
                new StyleInput(
                    UiTypographyRole.Label,
                    _font,
                    20f,
                    FontStyles.Italic,
                    Color.gray));

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_theme.Validate);

            Assert.That(exception.Message, Does.Contain("more than once"));
        }

        [Test]
        public void TryGetTextStyle_WhenRoleIsMissing_ReturnsFalse()
        {
            ConfigureStyles(
                _theme,
                new StyleInput(
                    UiTypographyRole.Body,
                    _font,
                    28f,
                    FontStyles.Normal,
                    Color.white));

            bool found = _theme.TryGetTextStyle(
                UiTypographyRole.Caption,
                out UiTextStyle style);

            Assert.That(found, Is.False);
            Assert.That(style, Is.Null);
        }

        [Test]
        public void UiTypographyRole_WhenEnumerated_PreservesStableValues()
        {
            UiTypographyRole[] roles =
                (UiTypographyRole[])Enum.GetValues(
                    typeof(UiTypographyRole));

            Assert.That(
                roles,
                Is.EqualTo(
                    new[]
                    {
                        UiTypographyRole.Display,
                        UiTypographyRole.Heading,
                        UiTypographyRole.Body,
                        UiTypographyRole.Label,
                        UiTypographyRole.Caption
                    }));
        }

        private static void ConfigureStyles(
            PresentationTheme theme,
            params StyleInput[] styles)
        {
            SerializedObject serialized = new SerializedObject(theme);
            SerializedProperty entries =
                serialized.FindProperty("textStyles");
            entries.arraySize = styles.Length;

            for (int index = 0; index < styles.Length; index++)
            {
                StyleInput input = styles[index];
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("role").enumValueIndex =
                    (int)input.Role;
                entry.FindPropertyRelative("font").objectReferenceValue =
                    input.Font;
                entry.FindPropertyRelative("fontSize").floatValue =
                    input.FontSize;
                entry.FindPropertyRelative("fontStyle").intValue =
                    (int)input.FontStyle;
                entry.FindPropertyRelative("color").colorValue =
                    input.Color;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private readonly struct StyleInput
        {
            public UiTypographyRole Role { get; }

            public TMP_FontAsset Font { get; }

            public float FontSize { get; }

            public FontStyles FontStyle { get; }

            public Color Color { get; }

            public StyleInput(
                UiTypographyRole role,
                TMP_FontAsset font,
                float fontSize,
                FontStyles fontStyle,
                Color color)
            {
                Role = role;
                Font = font;
                FontSize = fontSize;
                FontStyle = fontStyle;
                Color = color;
            }
        }
    }
}
