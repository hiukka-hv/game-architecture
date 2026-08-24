using System;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiDropdownViewTests
    {
        private GameObject _gameObject;
        private TMP_Dropdown _dropdown;
        private UGuiDropdownView _view;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "Dropdown",
                typeof(RectTransform),
                typeof(TMP_Dropdown));
            _gameObject.SetActive(false);
            _dropdown = _gameObject.GetComponent<TMP_Dropdown>();
            _view = _gameObject.AddComponent<UGuiDropdownView>();
            _gameObject.SetActive(true);
            InvokeLifecycle("OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void ValidateConfiguration_WhenTargetIsColocated_DiscoversTarget()
        {
            _view.ValidateConfiguration();

            Assert.That(_view.Dropdown, Is.SameAs(_dropdown));
            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void SetOptionsAndIndex_WhenDriven_DoesNotNotify()
        {
            int changeCount = 0;
            _view.SelectedIndexChanged += _ => changeCount++;

            _view.SetOptions(new[] { "English", "Vietnamese" });
            _view.SetSelectedIndex(1);

            Assert.That(_dropdown.options, Has.Count.EqualTo(2));
            Assert.That(_dropdown.options[0].text, Is.EqualTo("English"));
            Assert.That(_view.SelectedIndex, Is.EqualTo(1));
            Assert.That(changeCount, Is.Zero);
        }

        [Test]
        public void NativeValueChange_WhenValid_ForwardsOneSemanticEvent()
        {
            _view.SetOptions(new[] { "English", "Vietnamese" });
            int selectedIndex = -1;
            int changeCount = 0;
            _view.SelectedIndexChanged += index =>
            {
                selectedIndex = index;
                changeCount++;
            };

            _dropdown.value = 1;

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(selectedIndex, Is.EqualTo(1));
        }

        [Test]
        public void InvalidInputs_AreRejectedBeforeStateMutation()
        {
            _view.SetOptions(new[] { "English", "Vietnamese" });
            _view.SetSelectedIndex(1);

            Assert.Throws<ArgumentNullException>(
                () => _view.SetOptions(null));
            Assert.Throws<ArgumentException>(
                () => _view.SetOptions(new[] { "English", null }));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => _view.SetSelectedIndex(2));

            Assert.That(_dropdown.options, Has.Count.EqualTo(2));
            Assert.That(_view.SelectedIndex, Is.EqualTo(1));
        }

        [Test]
        public void Listener_WhenReenabled_RemainsSingleOwnedSubscription()
        {
            _view.SetOptions(new[] { "English", "Vietnamese" });
            int changeCount = 0;
            _view.SelectedIndexChanged += _ => changeCount++;

            InvokeLifecycle("OnDisable");
            InvokeLifecycle("OnEnable");
            InvokeLifecycle("OnEnable");
            _dropdown.value = 1;

            Assert.That(changeCount, Is.EqualTo(1));
        }

        private void InvokeLifecycle(string methodName)
        {
            MethodInfo method = typeof(UGuiDropdownView).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }
    }
}
