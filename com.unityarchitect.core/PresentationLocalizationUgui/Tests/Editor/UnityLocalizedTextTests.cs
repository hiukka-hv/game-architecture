using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Localization.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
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

        [UnityTest]
        public IEnumerator ScopeInspector_WhenOwnershipChanges_RefreshesAndIgnoresNestedScope()
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_scope);
            try
            {
                yield return null;
                InvokeScopeInspector(editor, "RefreshSnapshot");
                object first = ReadScopeSnapshot(editor);
                Assert.That(ScopeSnapshotCount(first), Is.EqualTo("1"));
                for (int index = 0; index < 10; index++)
                {
                    InvokeScopeInspector(editor, "RefreshSnapshot");
                    Assert.That(ReadScopeSnapshot(editor), Is.SameAs(first));
                }

                _localizedText.gameObject.SetActive(false);
                Undo.IncrementCurrentGroup();
                UnityLocalizationScope nested = Undo.AddComponent<UnityLocalizationScope>(_localizedText.gameObject);
                yield return null;
                yield return null;
                InvokeScopeInspector(editor, "RefreshSnapshot");
                Assert.That(ScopeSnapshotCount(ReadScopeSnapshot(editor)), Is.EqualTo("0"));
                Undo.IncrementCurrentGroup();
                Undo.DestroyObjectImmediate(nested);
                yield return null;
                yield return null;
                InvokeScopeInspector(editor, "RefreshSnapshot");
                Assert.That(ScopeSnapshotCount(ReadScopeSnapshot(editor)), Is.EqualTo("1"));
                Undo.PerformUndo();
                Assert.That(_localizedText.GetComponent<UnityLocalizationScope>(), Is.Not.Null);
                InvokeScopeInspector(editor, "RefreshSnapshot");
                Assert.That(ScopeSnapshotCount(ReadScopeSnapshot(editor)), Is.EqualTo("0"));

                InvokeScopeInspector(editor, "QueueRefresh");
                InvokeScopeInspector(editor, "OnDisable");
                InvokeScopeInspector(editor, "QueueRefresh");
                InvokeScopeInspector(editor, "RefreshSnapshot");
                Assert.That(ReadScopeSnapshot(editor), Is.Null);
                Assert.That(EditorApplication.delayCall == null ||
                    Array.TrueForAll(EditorApplication.delayCall.GetInvocationList(),
                        callback => !ReferenceEquals(callback.Target, editor)), Is.True);
                InvokeScopeInspector(editor, "OnEnable");
                InvokeScopeInspector(editor, "RefreshSnapshot");
                Assert.That(ScopeSnapshotCount(ReadScopeSnapshot(editor)), Is.EqualTo("0"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(editor);
                Undo.ClearUndo(_localizedText.gameObject);
            }
        }

        private static void InvokeScopeInspector(UnityEditor.Editor editor, string method)
        {
            editor.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(editor, null);
        }

        private static object ReadScopeSnapshot(UnityEditor.Editor editor)
        {
            return editor.GetType().GetField("_snapshot",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
        }

        private static string ScopeSnapshotCount(object snapshot)
        {
            return (string)snapshot.GetType().GetProperty("Count").GetValue(snapshot);
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void CanAuthor_WhenEditorBusy_RejectsMutation(bool playing, bool compiling, bool updating, bool expected)
        {
            MethodInfo method = typeof(UnityLocalizedTextEditor).GetMethod("CanAuthor",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { playing, compiling, updating }), Is.EqualTo(expected));
        }

        [Test]
        public void Inspector_WhenFontProfileAssignedAndCleared_SupportsSerializedUndo()
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_localizedText);
            try
            {
                Assert.That(editor, Is.TypeOf<UnityLocalizedTextEditor>());
                SerializedProperty property = (SerializedProperty)typeof(UnityLocalizedTextEditor)
                    .GetField("_fontProfile", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(editor);
                Assert.That(property.propertyPath, Is.EqualTo("fontProfile"));
                Assert.That(property.objectReferenceValue, Is.SameAs(_fontProfile));
                property.objectReferenceValue = null;
                property.serializedObject.ApplyModifiedProperties();
                Assert.That(_localizedText.FontProfile, Is.Null);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(_localizedText.FontProfile, Is.SameAs(_fontProfile));
            }
            finally
            {
                Undo.ClearUndo(_localizedText);
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void AssignKey_WhenIdle_SupportsUndo()
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_localizedText);
            string original = _localizedText.LocalizationKey;
            try
            {
                typeof(UnityLocalizedTextEditor).GetMethod("AssignKey",
                    BindingFlags.Instance | BindingFlags.NonPublic).Invoke(editor, new object[] { "test.key" });
                Assert.That(_localizedText.LocalizationKey, Is.EqualTo("test.key"));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(_localizedText.LocalizationKey, Is.EqualTo(original));
            }
            finally
            {
                Undo.ClearUndo(_localizedText);
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void KeySelection_WhenActiveConfigOrInlineTableChanges_RejectsOldMenu()
        {
            LocalizationConfig previous = LocalizationConfigEditorUtility.GetActiveConfig();
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();
            LocalizationConfig target = ScriptableObject.CreateInstance<LocalizationConfig>();
            try
            {
                SerializedObject configOwner = new SerializedObject(config);
                SerializedProperty tables = configOwner.FindProperty("tables");
                tables.arraySize = 1;
                SerializedProperty table = tables.GetArrayElementAtIndex(0);
                table.FindPropertyRelative("locale").stringValue = "en";
                SerializedProperty entries = table.FindPropertyRelative("entries");
                entries.arraySize = 1;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("key").stringValue = "key";
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("value").stringValue = "Value";
                configOwner.ApplyModifiedPropertiesWithoutUndo();
                SetTestActiveConfig(config);
                Assert.That(LocalizationKeyDrawer.ApplySelection(new UnityEngine.Object[] { target },
                    "defaultLocale", "key", config, new EditorUiSelectionSnapshot(target),
                    new EditorUiSelectionSnapshot(config)), Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(target.DefaultLocale, Is.EqualTo("en"));
                EditorUiSelectionSnapshot source = new EditorUiSelectionSnapshot(config);
                EditorUiSelectionSnapshot destination = new EditorUiSelectionSnapshot(target);
                SetTestActiveConfig(target);
                Assert.That(LocalizationKeyDrawer.ApplySelection(new UnityEngine.Object[] { target },
                    "defaultLocale", "key", config, destination, source), Is.False);
                SetTestActiveConfig(config);
                SerializedObject owner = new SerializedObject(config);
                owner.FindProperty("tables").arraySize = 0;
                owner.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(LocalizationKeyDrawer.ApplySelection(new UnityEngine.Object[] { target },
                    "defaultLocale", "key", config, destination, source), Is.False);
                Assert.That(target.DefaultLocale, Is.EqualTo("en"));
            }
            finally
            {
                Undo.ClearUndo(target);
                SetTestActiveConfig(previous);
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void SetTestActiveConfig(LocalizationConfig config)
        {
            typeof(LocalizationConfigEditorUtility).GetField("_activeConfig",
                BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, config);
            typeof(LocalizationConfigEditorUtility).GetField("_activeConfigResolved",
                BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true);
        }

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LocalizationScope");
            _root.SetActive(false);
            _uiScope = _root.AddComponent<UnityUIScope>();
            _scope = _root.AddComponent<UnityLocalizationScope>();

            GameObject textObject = new GameObject("LocalizedText", typeof(RectTransform));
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
            _fontProfile = CreateFontProfile(_defaultFont, ("en", _defaultFont), ("vi", _vietnameseFont));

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

            Assert.That(_target.text, Is.EqualTo("localized:ui.second"));
            Assert.That(_localization.GetCallCount, Is.EqualTo(callsBeforeChange + 1));
            Assert.That(_localizedText.LocalizationKey, Is.EqualTo("ui.second"));
        }

        [Test]
        public void SetLocalizationKey_WhenUnchanged_AvoidsRedundantRefresh()
        {
            int callsBeforeChange = _localization.GetCallCount;

            _localizedText.SetLocalizationKey("ui.first");

            Assert.That(_localization.GetCallCount, Is.EqualTo(callsBeforeChange));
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

            Assert.That(_target.text, Is.EqualTo("formatted:ui.first:3,items"));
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
        public void LocaleChanged_WhenOneTextFails_StillRendersTheOtherTexts()
        {
            var brokenObject = new GameObject("Broken", typeof(RectTransform));
            brokenObject.transform.SetParent(_root.transform, false);
            var brokenTarget = brokenObject.AddComponent<TextMeshProUGUI>();
            var broken = brokenObject.AddComponent<UnityLocalizedText>();
            var serialized = new SerializedObject(broken);
            serialized.FindProperty("target").objectReferenceValue = brokenTarget;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // Edit Mode does not send OnEnable to a component added after the scope was initialized.
            typeof(UnityLocalizedText)
                .GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(broken, null);
            broken.SetLocalizationKey("ui.broken");
            _localization.FailingKey = "ui.broken";

            Assert.Throws<InvalidOperationException>(() => _localization.RaiseLocaleChanged("vi"));

            Assert.That(_target.font, Is.SameAs(_vietnameseFont));
        }

        [Test]
        public void FontProfile_WhenLocaleIsUnknown_UsesDefaultFont()
        {
            _localization.RaiseLocaleChanged("unknown");

            Assert.That(_target.font, Is.SameAs(_defaultFont));
        }

        // Shell prefabs carry no profile, so a game's profile reaches every text through the application.
        [Test]
        public void LocaleChanged_WhenTextHasNoProfile_UsesTheApplicationProfile()
        {
            var root = new GameObject("ApplicationProfileScope");
            root.SetActive(false);
            try
            {
                UnityUIScope uiScope = root.AddComponent<UnityUIScope>();
                root.AddComponent<UnityLocalizationScope>();
                var textObject = new GameObject("Text", typeof(RectTransform));
                textObject.transform.SetParent(root.transform, false);
                TextMeshProUGUI target = textObject.AddComponent<TextMeshProUGUI>();
                UnityLocalizedText text = textObject.AddComponent<UnityLocalizedText>();
                var serialized = new SerializedObject(text);
                serialized.FindProperty("target").objectReferenceValue = target;
                serialized.FindProperty("localizationKey").stringValue = "ui.first";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(true);
                uiScope.Initialize(new TestServiceProvider(_localization, _fontProfile));
                uiScope.Enter();

                _localization.RaiseLocaleChanged("vi");

                Assert.That(target.font, Is.SameAs(_vietnameseFont));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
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
            private readonly LocalizedFontProfile _fontProfile;

            public TestServiceProvider(ILocalizationService localization, LocalizedFontProfile fontProfile = null)
            {
                _localization = localization;
                _fontProfile = fontProfile;
            }

            public object GetService(Type serviceType)
            {
                if (serviceType == typeof(ILocalizedFontProfileSource))
                {
                    return _fontProfile == null ? null : new FontProfileSource(_fontProfile);
                }

                return serviceType == typeof(ILocalizationService)
                    ? _localization
                    : null;
            }
        }

        private sealed class FontProfileSource : ILocalizedFontProfileSource
        {
            public FontProfileSource(LocalizedFontProfile current)
            {
                Current = current;
            }

            public LocalizedFontProfile Current { get; }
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

            public string FailingKey { get; set; }

            public string Get(string key, string fallback = null)
            {
                GetCallCount++;

                if (key == FailingKey)
                {
                    throw new InvalidOperationException("Broken key.");
                }

                return $"localized:{key}";
            }

            public string Format(string key, params object[] arguments)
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
