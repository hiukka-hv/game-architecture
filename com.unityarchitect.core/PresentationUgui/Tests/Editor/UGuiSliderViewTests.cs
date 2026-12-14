using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiSliderViewTests
    {
        private GameObject _gameObject;
        private Slider _slider;
        private UGuiSliderView _view;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "Slider",
                typeof(RectTransform),
                typeof(Slider));
            _gameObject.SetActive(false);
            _slider = _gameObject.GetComponent<Slider>();
            _slider.minValue = 0f;
            _slider.maxValue = 1f;
            _slider.value = 0.25f;
            _view = _gameObject.AddComponent<UGuiSliderView>();
            _gameObject.SetActive(true);
            InvokeLifecycle("OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void ValidateConfiguration_WhenTargetIsColocated_DiscoversTarget()
        {
            _view.ValidateConfiguration();

            Assert.That(_view.Target, Is.SameAs(_slider));
            Assert.That(_view.Value, Is.EqualTo(0.25f));
        }

        [Test]
        public void SetValue_WhenDriven_ClampsWithoutNotifying()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            _view.SetValue(2f);

            Assert.That(_view.Value, Is.EqualTo(1f));
            Assert.That(changeCount, Is.Zero);
        }

        [Test]
        public void NativeValueChange_WhenRaised_ForwardsOneSemanticEvent()
        {
            float changedValue = -1f;
            int changeCount = 0;
            _view.ValueChanged += value =>
            {
                changedValue = value;
                changeCount++;
            };

            _slider.value = 0.75f;

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(changedValue, Is.EqualTo(0.75f));
        }

        [Test]
        public void SetState_WhenDriven_UpdatesNativeControlAndVisibility()
        {
            _view.SetInteractable(false);
            _view.SetVisible(false);

            Assert.That(_slider.interactable, Is.False);
            Assert.That(_view.IsInteractable, Is.False);
            Assert.That(_view.IsVisible, Is.False);

            _view.SetVisible(true);
            Assert.That(_view.IsVisible, Is.True);
        }

        [Test]
        public void Listener_WhenReenabled_RemainsSingleOwnedSubscription()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            InvokeLifecycle("OnDisable");
            InvokeLifecycle("OnEnable");
            InvokeLifecycle("OnEnable");
            _slider.value = 0.5f;

            Assert.That(changeCount, Is.EqualTo(1));
        }

        private void InvokeLifecycle(string methodName)
        {
            MethodInfo method = typeof(UGuiSliderView).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }
    }
}
