using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiSwitchViewTests
    {
        private GameObject _root;
        private RectTransform _handle;
        private Image _track;
        private Toggle _toggle;
        private UGuiToggleVisualStateView _visualState;
        private UGuiSwitchView _view;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject(
                "Switch",
                typeof(RectTransform),
                typeof(Toggle));
            _root.SetActive(false);
            _toggle = _root.GetComponent<Toggle>();

            GameObject trackObject = new GameObject(
                "Track",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            trackObject.transform.SetParent(_root.transform, false);
            _track = trackObject.GetComponent<Image>();

            GameObject handleObject = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            handleObject.transform.SetParent(_root.transform, false);
            _handle = handleObject.GetComponent<RectTransform>();

            _visualState =
                _root.AddComponent<UGuiToggleVisualStateView>();
            ConfigureVisualState();

            _view = _root.AddComponent<UGuiSwitchView>();
            SerializedObject serialized = new SerializedObject(_view);
            serialized.FindProperty("target").objectReferenceValue = _toggle;
            serialized.FindProperty("handle").objectReferenceValue = _handle;
            serialized.FindProperty("visualState").objectReferenceValue =
                _visualState;
            serialized.FindProperty("transitionDuration").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _root.SetActive(true);
            InvokeLifecycle("OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void SetIsOn_WhenDriven_MovesHandleWithoutNotifying()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            _view.SetIsOn(true);

            Assert.That(_view.IsOn, Is.True);
            Assert.That(changeCount, Is.Zero);
            Assert.That(_handle.anchoredPosition.x, Is.EqualTo(16f));
        }

        [Test]
        public void NativeValueChange_WhenRaised_UpdatesVisualAndNotifiesOnce()
        {
            int changeCount = 0;
            bool changedValue = false;
            _view.ValueChanged += value =>
            {
                changedValue = value;
                changeCount++;
            };

            _toggle.isOn = true;

            Assert.That(changedValue, Is.True);
            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(_handle.anchoredPosition.x, Is.EqualTo(16f));
            Assert.That(_track.color.b, Is.GreaterThan(_track.color.r));
        }

        [Test]
        public void SetInteractable_WhenDisabled_PreservesStateAndDimsTrack()
        {
            _view.SetIsOn(true);
            float enabledAlpha = _track.color.a;

            _view.SetInteractable(false);

            Assert.That(_view.IsInteractable, Is.False);
            Assert.That(_view.IsOn, Is.True);
            Assert.That(_handle.anchoredPosition.x, Is.EqualTo(16f));
            Assert.That(_track.color.a, Is.LessThan(enabledAlpha));
        }

        [Test]
        public void Listener_WhenReenabled_RemainsSingleSubscription()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            InvokeLifecycle("OnDisable");
            InvokeLifecycle("OnEnable");
            InvokeLifecycle("OnEnable");
            _toggle.isOn = true;

            Assert.That(changeCount, Is.EqualTo(1));
        }

        [Test]
        public void ValidateConfiguration_WhenConfigured_DoesNotThrow()
        {
            Assert.That(
                () => _view.ValidateConfiguration(),
                Throws.Nothing);
        }

        [Test]
        public void SetVisible_WhenDriven_UpdatesStateWithoutNotifying()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            _view.SetVisible(false);

            Assert.That(_view.IsVisible, Is.False);
            Assert.That(changeCount, Is.Zero);

            _view.SetVisible(true);

            Assert.That(_view.IsVisible, Is.True);
            Assert.That(changeCount, Is.Zero);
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
                _track;
            SerializedProperty states =
                imageBinding.FindPropertyRelative("states");
            states.arraySize = 3;
            ConfigureImageState(
                states.GetArrayElementAtIndex(0),
                UGuiToggleVisualStateView.VisualState.Off,
                new Color(0.22f, 0.25f, 0.31f, 1f));
            ConfigureImageState(
                states.GetArrayElementAtIndex(1),
                UGuiToggleVisualStateView.VisualState.On,
                new Color(0.12f, 0.48f, 0.92f, 1f));
            ConfigureImageState(
                states.GetArrayElementAtIndex(2),
                UGuiToggleVisualStateView.VisualState.Disabled,
                new Color(0.28f, 0.3f, 0.34f, 0.55f));
            serialized.FindProperty("objectBindings").arraySize = 0;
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

        private void InvokeLifecycle(string methodName)
        {
            MethodInfo method = typeof(UGuiSwitchView).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }
    }
}
