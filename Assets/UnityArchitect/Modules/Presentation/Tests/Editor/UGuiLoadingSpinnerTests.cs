using System;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiLoadingSpinnerTests
    {
        private GameObject _gameObject;
        private UGuiLoadingSpinner _spinner;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "LoadingSpinner",
                typeof(RectTransform));
            _spinner =
                _gameObject.AddComponent<UGuiLoadingSpinner>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Tick_WhenQuarterSecond_RotatesUsingUnscaledDelta()
        {
            _spinner.Tick(0.25f);

            float rotation = Mathf.DeltaAngle(
                0f,
                _spinner.Target.localEulerAngles.z);
            Assert.That(rotation, Is.EqualTo(-60f).Within(0.001f));
        }

        [Test]
        public void Tick_WhenDeltaIsNegative_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => _spinner.Tick(-0.01f));
        }
    }
}
