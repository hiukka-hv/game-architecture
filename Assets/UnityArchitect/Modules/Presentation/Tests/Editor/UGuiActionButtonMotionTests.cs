using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiActionButtonMotionTests
    {
        private Button _button;
        private Image _background;
        private CanvasGroup _canvasGroup;
        private UGuiActionButtonMotionConfig _config;
        private GameObject _gameObject;
        private UGuiActionButtonMotion _motion;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<
                UGuiActionButtonMotionConfig>();
            _gameObject = new GameObject(
                "ActionButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(Button));
            _gameObject.SetActive(false);
            _button = _gameObject.GetComponent<Button>();
            _background = _gameObject.GetComponent<Image>();
            _button.transition = Selectable.Transition.None;
            _canvasGroup = _gameObject.GetComponent<CanvasGroup>();
            _motion =
                _gameObject.AddComponent<UGuiActionButtonMotion>();

            SerializedObject serialized = new SerializedObject(_motion);
            serialized.FindProperty("button").objectReferenceValue =
                _button;
            serialized.FindProperty("motionTarget").objectReferenceValue =
                _gameObject.GetComponent<RectTransform>();
            serialized.FindProperty("background").objectReferenceValue =
                _background;
            serialized.FindProperty("canvasGroup").objectReferenceValue =
                _canvasGroup;
            serialized.FindProperty("config").objectReferenceValue =
                _config;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _gameObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void ValidateConfiguration_WhenButtonOwnsTransition_Throws()
        {
            _button.transition = Selectable.Transition.ColorTint;

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_motion.ValidateConfiguration);

            Assert.That(exception.Message, Does.Contain("native Unity Button transition"));
            Assert.That(exception.Message, Does.Contain("None"));
        }

        [Test]
        public void PointerRelease_AnimatesPressedOvershootAndRestingScale()
        {
            _motion.OnPointerDown(null);
            _motion.Tick(_config.TransitionDuration);

            Assert.That(
                _motion.MotionTarget.localScale.x,
                Is.EqualTo(_config.PressedScale).Within(0.0001f));

            _motion.OnPointerUp(null);
            _motion.Tick(_config.ReleaseDuration * 0.5f);

            Assert.That(
                _motion.MotionTarget.localScale.x,
                Is.EqualTo(_config.ReleaseOvershootScale).Within(0.0001f));

            _motion.Tick(_config.ReleaseDuration * 0.5f);

            Assert.That(
                _motion.MotionTarget.localScale.x,
                Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void SetInteractionState_WhenDisabled_AppliesDisabledAlpha()
        {
            _motion.SetInteractionState(false, false, true);

            Assert.That(
                _canvasGroup.alpha,
                Is.EqualTo(_config.DisabledAlpha).Within(0.0001f));
        }

        [Test]
        public void SetInteractionState_WhenBusy_AppliesBusyTintAtFullAlpha()
        {
            _motion.SetInteractionState(false, true, true);

            Assert.That(_motion.IsBusy, Is.True);
            Assert.That(
                _background.color.r,
                Is.EqualTo(_config.BusyBrightness).Within(0.0001f));
            Assert.That(_canvasGroup.alpha, Is.EqualTo(1f).Within(0.0001f));
        }
    }
}
