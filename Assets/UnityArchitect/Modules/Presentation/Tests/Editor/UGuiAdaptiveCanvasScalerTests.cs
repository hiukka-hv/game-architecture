using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiAdaptiveCanvasScalerTests
    {
        private UGuiAdaptiveCanvasScaler _adaptiveScaler;
        private CanvasScaler _canvasScaler;
        private GameObject _gameObject;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            _canvasScaler = _gameObject.GetComponent<CanvasScaler>();
            _adaptiveScaler =
                _gameObject.AddComponent<UGuiAdaptiveCanvasScaler>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Apply_WhenLandscape_UsesLandscapeReferenceAndExpand()
        {
            bool changed = _adaptiveScaler.Apply(2732, 2048);

            Assert.That(changed, Is.True);
            Assert.That(
                _canvasScaler.uiScaleMode,
                Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(
                _canvasScaler.screenMatchMode,
                Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(
                _canvasScaler.referenceResolution,
                Is.EqualTo(new Vector2(1920f, 1080f)));
        }

        [Test]
        public void Apply_WhenPortrait_UsesPortraitReferenceAndExpand()
        {
            _adaptiveScaler.Apply(2048, 2732);

            Assert.That(
                _canvasScaler.screenMatchMode,
                Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(
                _canvasScaler.referenceResolution,
                Is.EqualTo(new Vector2(1080f, 1920f)));
        }

        [Test]
        public void Apply_WhenOrientationChanges_UpdatesReferenceResolution()
        {
            _adaptiveScaler.Apply(1920, 1080);

            bool changed = _adaptiveScaler.Apply(1080, 1920);

            Assert.That(changed, Is.True);
            Assert.That(
                _canvasScaler.referenceResolution,
                Is.EqualTo(_adaptiveScaler.PortraitReferenceResolution));
            Assert.That(
                _adaptiveScaler.LandscapeReferenceResolution,
                Is.EqualTo(new Vector2(1920f, 1080f)));
        }

        [Test]
        public void Apply_WhenScreenSizeRepeats_PerformsNoSecondUpdate()
        {
            _adaptiveScaler.Apply(2732, 2048);

            bool changedAgain = _adaptiveScaler.Apply(2732, 2048);

            Assert.That(changedAgain, Is.False);
        }

        [Test]
        public void Apply_WhenDimensionIsNotPositive_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => _adaptiveScaler.Apply(0, 1080));
        }

        [TestCase(0, 1080)]
        [TestCase(1920, 0)]
        public void Refresh_WhenTheScreenIsEmpty_KeepsTheScaleUntilItHasASize(int width, int height)
        {
            _adaptiveScaler.Apply(1920, 1080);

            Assert.That(_adaptiveScaler.Refresh(width, height), Is.False);
            Assert.That(_canvasScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

            Assert.That(_adaptiveScaler.Refresh(1080, 1920), Is.True);
        }

        [Test]
        public void Refresh_WhenCalled_UsesCurrentScreenWithoutThrowing()
        {
            Assert.DoesNotThrow(() => _adaptiveScaler.Refresh());
        }
    }
}
