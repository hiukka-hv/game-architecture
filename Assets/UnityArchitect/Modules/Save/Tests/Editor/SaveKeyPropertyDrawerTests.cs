using System;
using System.Reflection;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save.Editor;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    [TestFixture]
    public sealed class SaveKeyPropertyDrawerTests
    {
        private SaveKeyHolder _holder;
        private SaveKeyHolder _secondHolder;
        private SaveKeyInteractionWindow _window;
        private EditorWindow _previousFocus;
        private UnityEngine.Object[] _previousSelection;

        [SetUp]
        public void SetUp()
        {
            _previousFocus = EditorWindow.focusedWindow;
            _previousSelection = Selection.objects;
            _holder = ScriptableObject.CreateInstance<SaveKeyHolder>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_window != null)
            {
                _window.Close();
            }

            if (_secondHolder != null)
            {
                Undo.ClearUndo(_secondHolder);
                UnityEngine.Object.DestroyImmediate(_secondHolder);
            }

            if (_holder != null)
            {
                Undo.ClearUndo(_holder);
                UnityEngine.Object.DestroyImmediate(_holder);
            }

            Selection.objects = _previousSelection;
            if (_previousFocus != null)
            {
                _previousFocus.Focus();
            }
        }

        private static void RequireEditorStyles()
        {
            if (Application.isBatchMode)
            {
                Assert.Ignore("Measuring the drawer needs Editor styles, which batch mode does not create.");
            }
        }

        [TestCase("profile_main")]
        [TestCase("slot-01")]
        [TestCase("hồ_sơ")]
        public void ValidationProjection_WhenKeyIsValid_MatchesRuntime(string key)
        {
            Assert.DoesNotThrow(() => SaveKeyValidator.Validate(key));
            Assert.That(GetValidationError(key), Is.Empty);
        }

        [TestCase("")]
        [TestCase(" leading")]
        [TestCase("trailing ")]
        [TestCase("bad/key")]
        public void ValidationProjection_WhenKeyIsInvalid_ExplainsFailure(string key)
        {
            Assert.Throws<ArgumentException>(() => SaveKeyValidator.Validate(key));
            Assert.That(GetValidationError(key), Is.Not.Empty);
        }

        [Test]
        public void HeightProjection_DoesNotMutateSerializedKey()
        {
            RequireEditorStyles();
            _holder.Key = "profile_main";
            var serialized = new SerializedObject(_holder);
            SerializedProperty key = serialized.FindProperty("Key");

            for (int index = 0; index < 20; index++)
            {
                Assert.That(GetHeightForWidth( 480f, false, false), Is.GreaterThan(0f));
            }

            Assert.That(key.stringValue, Is.EqualTo("profile_main"));
            Assert.That(_holder.Key, Is.EqualTo("profile_main"));
        }

        [Test]
        public void RenameGeometry_AtSupportedWidths_RemainsBounded()
        {
            RequireEditorStyles();
            float[] widths = { 240f, 280f, 320f, 480f, 680f, 780f };
            for (int index = 0; index < widths.Length; index++)
            {
                float height = GetHeightForWidth(widths[index], true, true);
                Assert.That(float.IsNaN(height), Is.False);
                Assert.That(float.IsInfinity(height), Is.False);
                Assert.That(height, Is.GreaterThan(0f));
            }

            Assert.That(
                GetHeightForWidth(240f, true, true),
                Is.GreaterThanOrEqualTo(
                    GetHeightForWidth(780f, true, true)));
        }

        [Test]
        public void RenameActions_ReserveEqualSpaceForLongestLabel()
        {
            RequireEditorStyles();
            MethodInfo getWidth = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetActionWidth",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo split = typeof(SaveKeyPropertyDrawer).GetMethod(
                "SplitActions",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(getWidth, Is.Not.Null);
            Assert.That(split, Is.Not.Null);

            float width = (float)getWidth.Invoke(
                null,
                new object[] { true, new GUIContent("Save") });
            var action = new Rect(0f, 0f, width, 20f);
            object[] arguments = { action, null, null };
            split.Invoke(null, arguments);
            var save = (Rect)arguments[1];
            var cancel = (Rect)arguments[2];

            Assert.That(cancel.width, Is.EqualTo(save.width).Within(0.001f));
            Assert.That(save.xMin, Is.GreaterThanOrEqualTo(action.xMin));
            Assert.That(cancel.xMin, Is.GreaterThanOrEqualTo(save.xMax));
            Assert.That(cancel.xMax, Is.LessThanOrEqualTo(action.xMax + 0.001f));
        }

        [Test]
        public void RenameControlName_IsStableAndScopedToTargetAndProperty()
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetRenameControlName",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            string first = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Key" });
            string repeated = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Key" });
            string otherProperty = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Nested.Key" });

            SaveKeyHolder second =
                ScriptableObject.CreateInstance<SaveKeyHolder>();
            try
            {
                string otherTarget = (string)method.Invoke(
                    null,
                    new object[] { second.GetInstanceID(), "Key" });

                Assert.That(first, Is.Not.Empty);
                Assert.That(repeated, Is.EqualTo(first));
                Assert.That(otherProperty, Is.Not.EqualTo(first));
                Assert.That(otherTarget, Is.Not.EqualTo(first));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void RenameContext_AfterSelectionBecomesMultiple_IsRejected()
        {
            SaveKeyHolder second =
                ScriptableObject.CreateInstance<SaveKeyHolder>();
            try
            {
                _holder.Key = "profile_main";
                second.Key = "profile_main";
                var serialized = new SerializedObject(
                    new UnityEngine.Object[] { _holder, second });
                SerializedProperty key = serialized.FindProperty("Key");
                MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                    "IsRenameContextValid",
                    BindingFlags.Static | BindingFlags.NonPublic);

                Assert.That(method, Is.Not.Null);
                Assert.That(
                    method.Invoke(null, new object[] { key }),
                    Is.EqualTo(false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [UnityTest]
        public IEnumerator Generate_WhenClicked_CommitsAndSupportsUndoRedo()
        {
            _holder.name = "PlayerProgress";
            yield return OpenInteraction(_holder);
            Click(_window.Action);
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("player-progress"));
            Undo.FlushUndoRecordObjects();
            Assert.That(Undo.GetCurrentGroupName(), Is.EqualTo("Modified Key in " + _holder.name));
            Undo.PerformUndo();
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.Null.Or.Empty);
            Undo.PerformRedo();
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("player-progress"));
        }

        [UnityTest]
        public IEnumerator Rename_WhenEditing_ValidatesDraftCancelCommitAndUndo()
        {
            _holder.Key = "original";
            yield return OpenInteraction(_holder);
            Click(_window.Action);
            yield return RepaintInteraction();
            Assert.That(_window.IsRenaming, Is.True);
            yield return EnterDraft("invalid/key");
            Click(_window.Save);
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("original"));
            Assert.That(_window.IsRenaming, Is.True);
            Click(_window.Cancel);
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("original"));
            Assert.That(_window.IsRenaming, Is.False);
            Click(_window.Action);
            yield return RepaintInteraction();
            yield return EnterDraft("renamed");
            Assert.That(_holder.Key, Is.EqualTo("original"));
            Click(_window.Save);
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("renamed"));
            Assert.That(_window.IsRenaming, Is.False);
            Undo.FlushUndoRecordObjects();
            Assert.That(Undo.GetCurrentGroupName(), Is.EqualTo("Modified Key in " + _holder.name));
            Undo.PerformUndo();
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("original"));
            Undo.PerformRedo();
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.EqualTo("renamed"));
        }

        [UnityTest]
        public IEnumerator Actions_WhenMultipleTargetsSelected_PreserveAllValues()
        {
            _holder.name = "First";
            _secondHolder = ScriptableObject.CreateInstance<SaveKeyHolder>();
            _secondHolder.name = "Second";
            yield return OpenInteraction(_holder, _secondHolder);
            Click(_window.Action);
            yield return RepaintInteraction();
            Assert.That(_holder.Key, Is.Null.Or.Empty);
            Assert.That(_secondHolder.Key, Is.Null.Or.Empty);
            _holder.Key = "first";
            _secondHolder.Key = "second";
            yield return RepaintInteraction();
            Click(_window.Action);
            yield return RepaintInteraction();
            Assert.That(_window.IsRenaming, Is.False);
            Assert.That(_holder.Key, Is.EqualTo("first"));
            Assert.That(_secondHolder.Key, Is.EqualTo("second"));
        }

        private IEnumerator OpenInteraction(params UnityEngine.Object[] targets)
        {
            if (Application.isBatchMode)
            {
                Assert.Ignore("Save Key interaction requires an interactive Editor.");
            }
            Undo.IncrementCurrentGroup();
            Selection.objects = targets;
            _window = ScriptableObject.CreateInstance<SaveKeyInteractionWindow>();
            _window.Serialized = new SerializedObject(targets);
            _window.titleContent = new GUIContent("Save Key Interaction Test");
            _window.position = new Rect(100f, 100f, 720f, 180f);
            _window.ShowUtility();
            _window.Focus();
            for (int frame = 0; frame < 60 && _window.Action.width <= 0f; frame++)
            {
                _window.Repaint();
                yield return null;
            }

            Assert.That(_window.Action.width, Is.GreaterThan(0f));
        }

        private IEnumerator RepaintInteraction()
        {
            _window.Repaint();
            yield return null;
            yield return null;
        }

        private IEnumerator EnterDraft(string text)
        {
            Click(_window.Control);
            _window.SendEvent(new Event
            {
                type = EventType.KeyDown,
                keyCode = KeyCode.A,
                modifiers = Application.platform == RuntimePlatform.OSXEditor
                    ? EventModifiers.Command : EventModifiers.Control
            });
            foreach (char character in text)
            {
                _window.SendEvent(new Event { type = EventType.KeyDown, character = character });
                _window.SendEvent(new Event { type = EventType.KeyUp, character = character });
            }

            yield return RepaintInteraction();
            Assert.That(_window.Draft, Is.EqualTo(text), "Native text input must update the actual draft.");
        }

        private void Click(Rect rect)
        {
            _window.SendEvent(new Event
            {
                type = EventType.MouseDown, mousePosition = rect.center, button = 0, clickCount = 1
            });
            _window.SendEvent(new Event
            {
                type = EventType.MouseUp, mousePosition = rect.center, button = 0, clickCount = 1
            });
        }

        private sealed class SaveKeyInteractionWindow : EditorWindow
        {
            public SerializedObject Serialized;
            public Rect Action;
            public Rect Control;
            public Rect Save;
            public Rect Cancel;
            public bool IsRenaming;
            public string Draft;

            private void OnGUI()
            {
                if (Serialized == null)
                {
                    return;
                }

                Serialized.Update();
                SerializedProperty property = Serialized.FindProperty("Key");
                GUIContent label = new GUIContent("Save Key");
                Rect bounds = new Rect(8f, 8f, position.width - 16f,
                    EditorGUI.GetPropertyHeight(property, label, true));
                EditorGUI.PropertyField(bounds, property, label, true);
                Serialized.ApplyModifiedProperties();
                const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
                Type drawer = typeof(SaveKeyPropertyDrawer);
                object key = drawer.GetMethod("GetStateKey", flags).Invoke(null, new object[] { property });
                object state = drawer.GetMethod("GetCurrentState", flags).Invoke(
                    null, new object[] { property, key, false });
                IsRenaming = state != null;
                Draft = state == null ? null : (string)state.GetType().GetProperty("Draft").GetValue(state);
                GUIContent action = new GUIContent(IsRenaming ? "Save" :
                    string.IsNullOrWhiteSpace(property.stringValue) ? "Generate" : "Rename");
                float width = (float)drawer.GetMethod("GetActionWidth", flags).Invoke(
                    null, new object[] { IsRenaming, action });
                EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(
                    bounds, EditorGUIUtility.singleLineHeight,
                    EditorUiProperty.GetLabelWidth(label), true, width);
                Action = layout.Action;
                Control = layout.Control;
                object[] split = { Action, null, null };
                drawer.GetMethod("SplitActions", flags).Invoke(null, split);
                Save = (Rect)split[1];
                Cancel = (Rect)split[2];
            }

            private void OnDisable()
            {
                Serialized?.Dispose();
                Serialized = null;
            }
        }

        private static string GetValidationError(string key)
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetValidationError",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (string)method.Invoke(null, new object[] { key });
        }

        private static float GetHeightForWidth(float width, bool isRenaming, bool hasValidation)
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetHeightForWidth",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (float)method.Invoke(
                null,
                new object[] { width, isRenaming, hasValidation, null });
        }

        private sealed class SaveKeyHolder : ScriptableObject
        {
            [SaveKey]
            public string Key;
        }
    }
}
