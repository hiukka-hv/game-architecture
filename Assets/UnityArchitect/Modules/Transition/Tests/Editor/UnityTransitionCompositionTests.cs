using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Transition.Tests
{
    [TestFixture]
    public sealed class UnityTransitionCompositionTests
    {
        private static readonly FieldInfo VisualCanvasGroupField =
            typeof(UnityCanvasGroupFadeTransitionVisual).GetField(
                "canvasGroup",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo BlockerCanvasGroupField =
            typeof(UnityTransitionInputBlocker).GetField(
                "canvasGroup",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CoverDurationField =
            typeof(TransitionConfig).GetField(
                "coverDuration",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _root;
        private TransitionConfig _config;

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }

            if (_root != null)
            {
                UnityEngine.Object.DestroyImmediate(_root);
            }

            _config = null;
            _root = null;
        }

        [Test]
        public async Task Visual_WhenImmediateOrZeroDuration_UpdatesOwnedCanvasGroup()
        {
            CreateHierarchy(
                out UnityCanvasGroupFadeTransitionVisual visual,
                out UnityTransitionInputBlocker blocker);

            visual.SetCoveredImmediate();
            Assert.That(visual.Alpha, Is.EqualTo(1f));
            Assert.That(visual.IsCovered, Is.True);

            visual.SetRevealedImmediate();
            Assert.That(visual.Alpha, Is.Zero);
            Assert.That(visual.IsCovered, Is.False);

            await visual.CoverAsync(0f, CancellationToken.None);
            Assert.That(visual.IsCovered, Is.True);
            await visual.RevealAsync(0f, CancellationToken.None);
            Assert.That(visual.IsCovered, Is.False);
            Assert.That(blocker.CanvasGroup, Is.Not.Null);
            Assert.That(
                async () => await visual.CoverAsync(float.NaN),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Config_WhenDurationIsInvalid_RejectsBeforeRegistration()
        {
            _config = ScriptableObject.CreateInstance<TransitionConfig>();
            Assert.That(CoverDurationField, Is.Not.Null);
            CoverDurationField.SetValue(_config, -1f);

            Assert.That(
                () => _config.Validate(),
                Throws.InvalidOperationException.With.Message.Contains(
                    "coverDuration"));
        }

        private void CreateHierarchy(
            out UnityCanvasGroupFadeTransitionVisual visual,
            out UnityTransitionInputBlocker blocker)
        {
            Assert.That(VisualCanvasGroupField, Is.Not.Null);
            Assert.That(BlockerCanvasGroupField, Is.Not.Null);

            _root = new GameObject(
                "TransitionRoot",
                typeof(Canvas),
                typeof(GraphicRaycaster));

            GameObject visualObject = new GameObject(
                "Visual",
                typeof(CanvasGroup),
                typeof(UnityCanvasGroupFadeTransitionVisual));
            visualObject.transform.SetParent(_root.transform, false);
            visual = visualObject.GetComponent<
                UnityCanvasGroupFadeTransitionVisual>();
            VisualCanvasGroupField.SetValue(
                visual,
                visualObject.GetComponent<CanvasGroup>());

            GameObject blockerObject = new GameObject(
                "InputBlocker",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(CanvasGroup),
                typeof(Image),
                typeof(UnityTransitionInputBlocker));
            blockerObject.transform.SetParent(_root.transform, false);
            blocker = blockerObject.GetComponent<UnityTransitionInputBlocker>();
            BlockerCanvasGroupField.SetValue(
                blocker,
                blockerObject.GetComponent<CanvasGroup>());

            visual.Validate();
            blocker.Validate();
        }
    }
}
