using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiToggleViewTests
    {
        private GameObject _gameObject;
        private Toggle _toggle;
        private UGuiToggleView _view;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "Toggle",
                typeof(RectTransform),
                typeof(Toggle));
            _gameObject.SetActive(false);
            _toggle = _gameObject.GetComponent<Toggle>();
            _view = _gameObject.AddComponent<UGuiToggleView>();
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

            Assert.That(_view.Target, Is.SameAs(_toggle));
            Assert.That(_view.IsOn, Is.False);
        }

        [Test]
        public void SetIsOn_WhenDriven_DoesNotNotify()
        {
            int changeCount = 0;
            _view.ValueChanged += _ => changeCount++;

            _view.SetIsOn(true);

            Assert.That(_view.IsOn, Is.True);
            Assert.That(changeCount, Is.Zero);
        }

        [Test]
        public void NativeValueChange_WhenRaised_ForwardsOneSemanticEvent()
        {
            bool changedValue = false;
            int changeCount = 0;
            _view.ValueChanged += value =>
            {
                changedValue = value;
                changeCount++;
            };

            _toggle.isOn = true;

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(changedValue, Is.True);
        }

        [Test]
        public void SetState_WhenDriven_UpdatesNativeControlAndVisibility()
        {
            _view.SetInteractable(false);
            _view.SetVisible(false);

            Assert.That(_toggle.interactable, Is.False);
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
            _toggle.isOn = true;

            Assert.That(changeCount, Is.EqualTo(1));
        }

        private void InvokeLifecycle(string methodName)
        {
            MethodInfo method = typeof(UGuiToggleView).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }
    }
}
