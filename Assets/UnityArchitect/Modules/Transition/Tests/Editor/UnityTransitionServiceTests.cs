using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Transition.Tests
{
    [TestFixture]
    public sealed class UnityTransitionServiceTests
    {
        private static readonly FieldInfo StartCoveredField =
            typeof(TransitionConfig).GetField(
                "startCovered",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo BlockerCanvasGroupField =
            typeof(UnityTransitionInputBlocker).GetField(
                "canvasGroup",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _canvasObject;
        private TransitionConfig _config;
        private StubTransitionVisual _visual;
        private UnityTransitionInputBlocker _blocker;
        private UnityTransitionService _service;

        [TearDown]
        public void TearDown()
        {
            _service?.Dispose();

            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }

            if (_canvasObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_canvasObject);
            }

            _service = null;
            _config = null;
            _canvasObject = null;
            _visual = null;
            _blocker = null;
        }

        [Test]
        [Timeout(5000)]
        public async Task CoverAsync_WhenVisualThrows_RestoresRevealedState()
        {
            CreateService(startCovered: false);
            _visual.CoverException =
                new InvalidOperationException("cover failed");

            InvalidOperationException caught = null;

            try
            {
                await _service.CoverAsync(0f);
            }
            catch (InvalidOperationException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.SameAs(_visual.CoverException));
            Assert.That(_visual.IsCovered, Is.False);
            Assert.That(_blocker.IsBlocking, Is.False);
            Assert.That(_service.IsCovered, Is.False);
            Assert.That(_service.IsTransitioning, Is.False);

            _visual.CoverException = null;
            await _service.CoverAsync(0f);

            Assert.That(_visual.IsCovered, Is.True);
            Assert.That(_blocker.IsBlocking, Is.True);
            Assert.That(_service.IsCovered, Is.True);
        }

        [Test]
        [Timeout(5000)]
        public async Task RevealAsync_WhenVisualThrows_RestoresCoveredState()
        {
            CreateService(startCovered: true);
            _visual.RevealException =
                new InvalidOperationException("reveal failed");

            InvalidOperationException caught = null;

            try
            {
                await _service.RevealAsync(0f);
            }
            catch (InvalidOperationException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.SameAs(_visual.RevealException));
            Assert.That(_visual.IsCovered, Is.True);
            Assert.That(_blocker.IsBlocking, Is.True);
            Assert.That(_service.IsCovered, Is.True);
            Assert.That(_service.IsTransitioning, Is.False);
        }

        [Test]
        [Timeout(5000)]
        public async Task CoverAsync_WhenCancelled_RestoresStateAndReleasesGate()
        {
            CreateService(startCovered: false);
            _visual.WaitForCancellation = true;

            using CancellationTokenSource cancellationSource =
                new CancellationTokenSource();

            UniTask operation = _service.CoverAsync(
                1f,
                cancellationSource.Token);

            await UniTask.Yield(PlayerLoopTiming.Update);
            cancellationSource.Cancel();

            OperationCanceledException caught = null;

            try
            {
                await operation;
            }
            catch (OperationCanceledException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.Not.Null);
            Assert.That(_visual.IsCovered, Is.False);
            Assert.That(_blocker.IsBlocking, Is.False);
            Assert.That(_service.IsCovered, Is.False);
            Assert.That(_service.IsTransitioning, Is.False);

            _visual.WaitForCancellation = false;
            await _service.CoverAsync(0f);

            Assert.That(_service.IsCovered, Is.True);
        }

        [Test]
        [Timeout(5000)]
        public async Task InterfaceOperations_WhenRepeated_PreserveRequestedState()
        {
            CreateService(startCovered: false);
            ITransitionService service = _service;

            await service.CoverAsync(CancellationToken.None);
            await service.CoverAsync(CancellationToken.None);

            Assert.That(service.IsCovered, Is.True);
            Assert.That(service.IsTransitioning, Is.False);
            Assert.That(_blocker.IsBlocking, Is.True);

            await service.RevealAsync(CancellationToken.None);
            await service.RevealAsync(CancellationToken.None);

            Assert.That(service.IsCovered, Is.False);
            Assert.That(service.IsTransitioning, Is.False);
            Assert.That(_blocker.IsBlocking, Is.False);

            service.SetCoveredImmediate();
            Assert.That(service.IsCovered, Is.True);
            service.SetRevealedImmediate();
            Assert.That(service.IsCovered, Is.False);
        }

        private void CreateService(bool startCovered)
        {
            _canvasObject = new GameObject(
                "TransitionTestCanvas",
                typeof(Canvas),
                typeof(GraphicRaycaster));

            GameObject visualObject =
                new GameObject("TransitionTestVisual");
            visualObject.transform.SetParent(
                _canvasObject.transform,
                false);
            _visual = visualObject.AddComponent<StubTransitionVisual>();

            GameObject blockerObject = new GameObject(
                "TransitionTestBlocker",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(CanvasGroup),
                typeof(Image),
                typeof(UnityTransitionInputBlocker));
            blockerObject.transform.SetParent(
                _canvasObject.transform,
                false);

            CanvasGroup canvasGroup =
                blockerObject.GetComponent<CanvasGroup>();
            _blocker =
                blockerObject.GetComponent<
                    UnityTransitionInputBlocker>();

            Assert.That(StartCoveredField, Is.Not.Null);
            Assert.That(BlockerCanvasGroupField, Is.Not.Null);
            BlockerCanvasGroupField.SetValue(_blocker, canvasGroup);

            _config = ScriptableObject.CreateInstance<TransitionConfig>();
            StartCoveredField.SetValue(_config, startCovered);

            _service = new UnityTransitionService(
                _visual,
                _blocker,
                _config);
        }

        private sealed class StubTransitionVisual :
            UnityTransitionVisual
        {
            private bool _isCovered;

            public Exception CoverException { get; set; }

            public Exception RevealException { get; set; }

            public bool WaitForCancellation { get; set; }

            public override bool IsCovered =>
                _isCovered;

            public override UniTask CoverAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                return ExecuteAsync(
                    true,
                    CoverException,
                    cancellationToken);
            }

            public override UniTask RevealAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                return ExecuteAsync(
                    false,
                    RevealException,
                    cancellationToken);
            }

            public override void SetCoveredImmediate()
            {
                _isCovered = true;
            }

            public override void SetRevealedImmediate()
            {
                _isCovered = false;
            }

            public override void Validate()
            {
            }

            private async UniTask ExecuteAsync(
                bool covered,
                Exception exception,
                CancellationToken cancellationToken)
            {
                _isCovered = covered;

                if (exception != null)
                {
                    throw exception;
                }

                while (WaitForCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }
            }
        }
    }
}
