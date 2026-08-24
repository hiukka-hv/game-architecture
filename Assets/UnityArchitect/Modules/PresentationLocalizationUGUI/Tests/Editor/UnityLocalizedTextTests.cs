using System;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Localization.Tests
{
    public sealed class UnityLocalizedTextTests
    {
        private GameObject _root;
        private UnityUIScope _uiScope;
        private UnityLocalizationScope _scope;
        private RecordingLocalizationService _localization;
        private TextMeshProUGUI _target;
        private UnityLocalizedText _localizedText;
        private TMP_FontAsset _defaultFont;
        private TMP_FontAsset _vietnameseFont;
        private LocalizedFontProfile _fontProfile;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LocalizationScope");
            _root.SetActive(false);
            _uiScope = _root.AddComponent<UnityUIScope>();
            _scope = _root.AddComponent<UnityLocalizationScope>();

            GameObject textObject = new GameObject(
                "LocalizedText",
                typeof(RectTransform));
            textObject.transform.SetParent(_root.transform, false);
            _target = textObject.AddComponent<TextMeshProUGUI>();
            _localizedText =
                textObject.AddComponent<UnityLocalizedText>();

            TMP_FontAsset sourceFont = TMP_Settings.defaultFontAsset;
            Assert.That(sourceFont, Is.Not.Null);
            _defaultFont = UnityEngine.Object.Instantiate(sourceFont);
            _defaultFont.name = "Default Font";
            _vietnameseFont = UnityEngine.Object.Instantiate(sourceFont);
            _vietnameseFont.name = "Vietnamese Font";
            _fontProfile = CreateFontProfile(
                _defaultFont,
                ("en", _defaultFont),
                ("vi", _vietnameseFont));

            SerializedObject serialized =
                new SerializedObject(_localizedText);
            serialized.FindProperty("target").objectReferenceValue =
                _target;
            serialized.FindProperty("localizationKey").stringValue =
                "ui.first";
            serialized.FindProperty("fontProfile").objectReferenceValue =
                _fontProfile;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _localization = new RecordingLocalizationService();
            _root.SetActive(true);
            _uiScope.Initialize(new TestServiceProvider(_localization));
            _uiScope.Enter();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_fontProfile);
            _defaultFont.atlasTextures = Array.Empty<Texture2D>();
            _defaultFont.material = null;
            _vietnameseFont.atlasTextures = Array.Empty<Texture2D>();
            _vietnameseFont.material = null;
            UnityEngine.Object.DestroyImmediate(_defaultFont);
            UnityEngine.Object.DestroyImmediate(_vietnameseFont);
        }

        [Test]
        public void UiScope_DiscoversLocalizationParticipant()
        {
            Assert.That(_uiScope.ParticipantCount, Is.EqualTo(1));
            Assert.That(_scope.IsInitialized, Is.True);
            Assert.That(_scope.Order, Is.EqualTo(0));
        }

        [Test]
        public void LocalizedText_ImplementsPresentationTextContract()
        {
            ILocalizedUiTextContent content = _localizedText;

            content.SetLiteralText("Ready");

            Assert.That(_target.text, Is.EqualTo("Ready"));
            Assert.That(_localizedText.LocalizationKey, Is.Empty);
        }

        [Test]
        public void SetLocalizationKey_WhenChanged_RefreshesActiveScope()
        {
            int callsBeforeChange = _localization.GetCallCount;

            _localizedText.SetLocalizationKey("ui.second");

            Assert.That(
                _target.text,
                Is.EqualTo("localized:ui.second"));
            Assert.That(
                _localization.GetCallCount,
                Is.EqualTo(callsBeforeChange + 1));
            Assert.That(
                _localizedText.LocalizationKey,
                Is.EqualTo("ui.second"));
        }

        [Test]
        public void SetLocalizationKey_WhenUnchanged_AvoidsRedundantRefresh()
        {
            int callsBeforeChange = _localization.GetCallCount;

            _localizedText.SetLocalizationKey("ui.first");

            Assert.That(
                _localization.GetCallCount,
                Is.EqualTo(callsBeforeChange));
        }

        [Test]
        public void SetLiteralText_ClearsLocalizationAndSurvivesLocaleRefresh()
        {
            _localizedText.SetArguments(3);
            _localizedText.SetLiteralText("Ready");

            _localization.RaiseLocaleChanged("vi");

            Assert.That(_target.text, Is.EqualTo("Ready"));
            Assert.That(_localizedText.LocalizationKey, Is.Empty);
            Assert.That(_localizedText.ArgumentCount, Is.Zero);
        }

        [Test]
        public void SetArguments_WhenChanged_RefreshesFormattedText()
        {
            _localizedText.SetArguments(3, "items");

            Assert.That(
                _target.text,
                Is.EqualTo("formatted:ui.first:3,items"));
            Assert.That(_localizedText.ArgumentCount, Is.EqualTo(2));
        }

        [Test]
        public void LocaleChanged_WhenFontProfileExists_SwitchesFont()
        {
            Assert.That(_target.font, Is.SameAs(_defaultFont));

            _localization.RaiseLocaleChanged("vi");

            Assert.That(_target.font, Is.SameAs(_vietnameseFont));
        }

        [Test]
        public void FontProfile_WhenLocaleIsUnknown_UsesDefaultFont()
        {
            _localization.RaiseLocaleChanged("unknown");

            Assert.That(_target.font, Is.SameAs(_defaultFont));
        }

        private static LocalizedFontProfile CreateFontProfile(
            TMP_FontAsset defaultFont,
            params (string Locale, TMP_FontAsset Font)[] entries)
        {
            LocalizedFontProfile profile =
                ScriptableObject.CreateInstance<LocalizedFontProfile>();
            SerializedObject serialized = new SerializedObject(profile);
            serialized.FindProperty("defaultFont").objectReferenceValue =
                defaultFont;
            SerializedProperty localeFonts =
                serialized.FindProperty("localeFonts");
            localeFonts.arraySize = entries.Length;
            for (int index = 0; index < entries.Length; index++)
            {
                SerializedProperty entry =
                    localeFonts.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("locale").stringValue =
                    entries[index].Locale;
                entry.FindPropertyRelative("font").objectReferenceValue =
                    entries[index].Font;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            profile.ValidateConfiguration();
            return profile;
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly ILocalizationService _localization;

            public TestServiceProvider(
                ILocalizationService localization)
            {
                _localization = localization;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(ILocalizationService)
                    ? _localization
                    : null;
            }
        }

        private sealed class RecordingLocalizationService :
            ILocalizationService
        {
            public string CurrentLocale { get; private set; } = "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales { get; } =
                new[] { "en", "vi" };
            public int GetCallCount { get; private set; }

            public event Action<string> LocaleChanged;

            public void SetLocale(string locale)
            {
                CurrentLocale = locale;
                RaiseLocaleChanged(locale);
            }

            public bool TryGet(string key, out string value)
            {
                value = Get(key);
                return true;
            }

            public string Get(string key, string fallback = null)
            {
                GetCallCount++;
                return $"localized:{key}";
            }

            public string Format(
                string key,
                params object[] arguments)
            {
                GetCallCount++;
                return $"formatted:{key}:{string.Join(",", arguments)}";
            }

            public void RaiseLocaleChanged(string locale)
            {
                CurrentLocale = locale;
                LocaleChanged?.Invoke(locale);
            }
        }
    }
}
