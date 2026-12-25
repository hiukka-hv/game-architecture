using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiSafeAreaFitterTests
    {
        private UGuiSafeAreaFitter _fitter;
        private GameObject _gameObject;
        private RectTransform _target;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "SafeArea",
                typeof(RectTransform));
            _target = _gameObject.GetComponent<RectTransform>();
            _fitter = _gameObject.AddComponent<UGuiSafeAreaFitter>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Apply_WhenSafeAreaChanges_UpdatesBothAnchorAxes()
        {
            bool changed = _fitter.Apply(
                new Rect(100f, 50f, 800f, 400f),
                new Vector2(1000f, 500f));

            Assert.That(changed, Is.True);
            Assert.That(_fitter.Target, Is.SameAs(_target));
            Assert.That(_fitter.ApplyHorizontal, Is.True);
            Assert.That(_fitter.ApplyVertical, Is.True);
            Assert.That(
                _target.anchorMin,
                Is.EqualTo(new Vector2(0.1f, 0.1f)));
            Assert.That(
                _target.anchorMax,
                Is.EqualTo(new Vector2(0.9f, 0.9f)));
        }

        [Test]
        public void Apply_WhenGeometryRepeats_PerformsNoSecondUpdate()
        {
            Rect safeArea = new Rect(100f, 50f, 800f, 400f);
            Vector2 screenSize = new Vector2(1000f, 500f);
            Assert.That(_fitter.Apply(safeArea, screenSize), Is.True);

            bool changedAgain = _fitter.Apply(safeArea, screenSize);

            Assert.That(changedAgain, Is.False);
        }

        [Test]
        public void Apply_WhenVerticalDisabled_PreservesVerticalAnchors()
        {
            _target.anchorMin = new Vector2(0f, 0.2f);
            _target.anchorMax = new Vector2(1f, 0.8f);
            SerializedObject serialized = new SerializedObject(_fitter);
            serialized.FindProperty("applyVertical").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _fitter.Apply(
                new Rect(100f, 50f, 800f, 400f),
                new Vector2(1000f, 500f));

            Assert.That(_fitter.ApplyVertical, Is.False);
            Assert.That(_target.anchorMin.y, Is.EqualTo(0.2f));
            Assert.That(_target.anchorMax.y, Is.EqualTo(0.8f));
            Assert.That(_target.anchorMin.x, Is.EqualTo(0.1f));
            Assert.That(_target.anchorMax.x, Is.EqualTo(0.9f));
        }

        [TestCase(0f, 500f)]
        [TestCase(1000f, 0f)]
        public void Refresh_WhenTheScreenIsEmpty_KeepsTheAnchorsUntilItHasASize(float width, float height)
        {
            var safeArea = new Rect(100f, 50f, 800f, 400f);
            _fitter.Apply(safeArea, new Vector2(1000f, 500f));

            Assert.That(_fitter.Refresh(Rect.zero, new Vector2(width, height)), Is.False);
            Assert.That(_target.anchorMin, Is.EqualTo(new Vector2(0.1f, 0.1f)));
            Assert.That(_target.anchorMax, Is.EqualTo(new Vector2(0.9f, 0.9f)));

            Assert.That(_fitter.Refresh(safeArea, new Vector2(2000f, 1000f)), Is.True);
        }

        [Test]
        public void Refresh_WhenCalled_UsesCurrentScreenWithoutThrowing()
        {
            Assert.DoesNotThrow(() => _fitter.Refresh());
        }
    }
}
