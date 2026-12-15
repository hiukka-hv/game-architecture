using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiToggleVisualStateViewTests
    {
        private static readonly Color OffColor =
            new Color(0.2f, 0.25f, 0.3f, 1f);
        private static readonly Color OnColor =
            new Color(0.1f, 0.5f, 0.9f, 1f);
        private static readonly Color DisabledColor =
            new Color(0.3f, 0.32f, 0.35f, 0.5f);

        private GameObject _canvasGroupRoot;
        private CanvasGroup _canvasGroup;
        private GameObject _root;
        private Image _background;
        private GameObject _indicator;
        private Toggle _toggle;
        private UGuiToggleView _toggleView;
        private UGuiToggleVisualStateView _visualState;

        [SetUp]
        public void SetUp()
        {
            _canvasGroupRoot = new GameObject(
                "Canvas Group",
                typeof(RectTransform),
                typeof(CanvasGroup));
            _canvasGroup = _canvasGroupRoot.GetComponent<CanvasGroup>();

            _root = new GameObject(
                "Toggle Visual State",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Toggle));
            _root.SetActive(false);
            _root.transform.SetParent(_canvasGroupRoot.transform, false);
            _background = _root.GetComponent<Image>();
            _toggle = _root.GetComponent<Toggle>();
            _toggle.targetGraphic = _background;
            _toggle.transition = Selectable.Transition.None;
            _toggle.SetIsOnWithoutNotify(false);

            _indicator = new GameObject(
                "Indicator",
                typeof(RectTransform));
            _indicator.transform.SetParent(_root.transform, false);

            _visualState =
                _root.AddComponent<UGuiToggleVisualStateView>();
            ConfigureVisualState();

            _toggleView = _root.AddComponent<UGuiToggleView>();
            SerializedObject serializedView =
                new SerializedObject(_toggleView);
            serializedView.FindProperty("target").objectReferenceValue =
                _toggle;
            serializedView.FindProperty("visualState").objectReferenceValue =
                _visualState;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_canvasGroupRoot);
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void CanAuthor_WhenEditorBusy_RejectsMutation(
            bool playing, bool compiling, bool updating, bool expected)
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_visualState);
            MethodInfo method = editor.GetType().GetMethod("CanAuthor",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { playing, compiling, updating }), Is.EqualTo(expected));
            UnityEngine.Object.DestroyImmediate(editor);
        }

        [Test]
        public void EditorPreview_WhenApplied_CanUndoVisualAndToggleState()
        {
            Color originalColor = _background.color;
            bool wasIndicatorActive = _indicator.activeSelf;
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_visualState);
            try
            {
                editor.GetType().GetMethod("ApplyPreview", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { _visualState, UGuiToggleVisualStateView.VisualState.On });
                Assert.That(_toggle.isOn, Is.True);
                Assert.That(_background.color, Is.EqualTo(OnColor));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(_toggle.isOn, Is.False);
                Assert.That(_background.color, Is.EqualTo(originalColor));
                Assert.That(_indicator.activeSelf, Is.EqualTo(wasIndicatorActive));
            }
            finally
            {
                foreach (UnityEngine.Object value in _visualState.GetPreviewTargets())
                {
                    Undo.ClearUndo(value);
                }

                Undo.ClearUndo(_toggle);
                Undo.ClearUndo(_toggleView);
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void VisualState_WhenInspected_ContainsOnlyThreeOwnedStates()
        {
            string[] names = Enum.GetNames(
                typeof(UGuiToggleVisualStateView.VisualState));

            Assert.That(
                names,
                Is.EqualTo(new[] { "Off", "On", "Disabled" }));
        }

        [Test]
        public void ValidateConfiguration_WhenConfigured_DoesNotThrow()
        {
            Assert.That(
                () => _visualState.ValidateConfiguration(),
                Throws.Nothing);
        }

        [Test]
        public void RefreshVisualState_WhenStateChanges_AppliesOwnedBindings()
        {
            _visualState.RefreshVisualState();

            AssertColor(_background.color, OffColor);
            Assert.That(_indicator.activeSelf, Is.False);

            _toggle.SetIsOnWithoutNotify(true);
            _visualState.RefreshVisualState();

            AssertColor(_background.color, OnColor);
            Assert.That(_indicator.activeSelf, Is.True);

            _toggle.interactable = false;
            _visualState.RefreshVisualState();

            AssertColor(_background.color, DisabledColor);
            Assert.That(_indicator.activeSelf, Is.False);
        }

        [Test]
        public void CanvasGroup_WhenInteractionRestored_RefreshesOnState()
        {
            _toggle.SetIsOnWithoutNotify(true);
            _visualState.RefreshVisualState();
            AssertColor(_background.color, OnColor);

            _canvasGroup.interactable = false;
            InvokeCanvasGroupChanged();
            AssertColor(_background.color, DisabledColor);

            _canvasGroup.interactable = true;
            InvokeCanvasGroupChanged();
            AssertColor(_background.color, OnColor);
        }

        [Test]
        public void CanvasGroupLock_WithoutADisabledEntry_KeepsTheOnOffArt()
        {
            SerializedObject serialized = new SerializedObject(_visualState);
            serialized.FindProperty("imageBindings").GetArrayElementAtIndex(0)
                .FindPropertyRelative("states").arraySize = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _toggle.SetIsOnWithoutNotify(true);
            _visualState.RefreshVisualState();

            _canvasGroup.interactable = false;
            InvokeCanvasGroupChanged();

            AssertColor(_background.color, OnColor);
        }

        [Test]
        public void NativeValueChange_WhenRaised_RefreshesBoundArt()
        {
            MethodInfo onEnable =
                typeof(UGuiToggleVisualStateView).GetMethod(
                    "OnEnable",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onEnable, Is.Not.Null);
            onEnable.Invoke(_visualState, null);
            _toggle.SetIsOnWithoutNotify(true);
            _toggle.onValueChanged.Invoke(true);

            AssertColor(_background.color, OnColor);
            Assert.That(_indicator.activeSelf, Is.True);
        }

        [Test]
        public void ToggleViewWrites_WhenDriven_RefreshVisualState()
        {
            _toggleView.SetIsOn(true);

            AssertColor(_background.color, OnColor);
            Assert.That(_indicator.activeSelf, Is.True);

            _toggleView.SetInteractable(false);

            AssertColor(_background.color, DisabledColor);
            Assert.That(_indicator.activeSelf, Is.False);
        }

        [Test]
        public void ValidateConfiguration_WhenBindingsMissing_ThrowsActionable()
        {
            SerializedObject serialized =
                new SerializedObject(_visualState);
            serialized.FindProperty("imageBindings").arraySize = 0;
            serialized.FindProperty("objectBindings").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => _visualState.ValidateConfiguration());

            Assert.That(
                exception.Message,
                Does.Contain("requires at least one image or object binding"));
        }

        private void ConfigureVisualState()
        {
            SerializedObject serialized =
                new SerializedObject(_visualState);
            serialized.FindProperty("toggle").objectReferenceValue = _toggle;

            SerializedProperty imageBindings =
                serialized.FindProperty("imageBindings");
            imageBindings.arraySize = 1;
            SerializedProperty imageBinding =
                imageBindings.GetArrayElementAtIndex(0);
            imageBinding.FindPropertyRelative("target").objectReferenceValue =
                _background;
            SerializedProperty states =
                imageBinding.FindPropertyRelative("states");
            states.arraySize = 3;
            ConfigureImageState(
                states.GetArrayElementAtIndex(0),
                UGuiToggleVisualStateView.VisualState.Off,
                OffColor);
            ConfigureImageState(
                states.GetArrayElementAtIndex(1),
                UGuiToggleVisualStateView.VisualState.On,
                OnColor);
            ConfigureImageState(
                states.GetArrayElementAtIndex(2),
                UGuiToggleVisualStateView.VisualState.Disabled,
                DisabledColor);

            SerializedProperty objectBindings =
                serialized.FindProperty("objectBindings");
            objectBindings.arraySize = 1;
            SerializedProperty objectBinding =
                objectBindings.GetArrayElementAtIndex(0);
            objectBinding.FindPropertyRelative("target").objectReferenceValue =
                _indicator;
            SerializedProperty activeStates =
                objectBinding.FindPropertyRelative("activeStates");
            activeStates.arraySize = 1;
            activeStates.GetArrayElementAtIndex(0).intValue =
                (int)UGuiToggleVisualStateView.VisualState.On;

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureImageState(
            SerializedProperty state,
            UGuiToggleVisualStateView.VisualState visualState,
            Color tint)
        {
            state.FindPropertyRelative("state").intValue = (int)visualState;
            state.FindPropertyRelative("overrideSprite").boolValue = false;
            state.FindPropertyRelative("overrideTint").boolValue = true;
            state.FindPropertyRelative("tint").colorValue = tint;
        }

        private static void AssertColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.001f));
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.001f));
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.001f));
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.001f));
        }

        private void InvokeCanvasGroupChanged()
        {
            MethodInfo callback =
                typeof(UGuiToggleVisualStateView).GetMethod(
                    "OnCanvasGroupChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(callback, Is.Not.Null);
            callback.Invoke(_visualState, null);
        }
    }
}
