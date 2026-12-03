using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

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

        [Test]
        [Timeout(5000)]
        public async Task CoverAsync_WhenPreCancelled_DoesNotMutatePresentation()
        {
            CreateService(false);
            int immediateCount = _visual.ImmediateCount;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                Assert.That(await CaptureFailureAsync(_service.CoverAsync(0f, source.Token).AsTask()),
                    Is.InstanceOf<OperationCanceledException>());
            }

            Assert.That(_visual.AnimationCount, Is.Zero);
            Assert.That(_visual.ImmediateCount, Is.EqualTo(immediateCount));
            Assert.That(_blocker.IsBlocking, Is.False);
            Assert.That(_service.IsCovered, Is.False);
        }

        [Test]
        [Timeout(5000)]
        public async Task RevealAsync_WhenVisualSucceedsAfterCancellation_RestoresCoveredState()
        {
            CreateService(true);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _visual.Completion = completion;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task run = _service.RevealAsync(1f, source.Token).AsTask();
                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    source.Cancel();
                    Assert.That(run.IsCompleted, Is.False);
                    completion.TrySetResult();
                    Assert.That(await CaptureFailureAsync(run), Is.InstanceOf<OperationCanceledException>());
                    Assert.That(_visual.IsCovered, Is.True);
                    Assert.That(_blocker.IsBlocking, Is.True);
                    Assert.That(_service.IsCovered, Is.True);
                    Assert.That(_service.IsTransitioning, Is.False);
                }
                finally
                {
                    completion.TrySetResult();
                    await CaptureFailureAsync(run);
                }
            }
        }

        [Test]
        [Timeout(5000)]
        public async Task Dispose_WhenActiveAndQueuedWorkExists_DefersResourceRelease()
        {
            CreateService(true);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _visual.Completion = completion;
            int immediateCount = _visual.ImmediateCount;
            Task active = _service.RevealAsync(1f).AsTask();
            Task queued = _service.CoverAsync(1f).AsTask();
            try
            {
                Assert.That(active.IsCompleted, Is.False);
                Assert.That(queued.IsCompleted, Is.False);
                _service.Dispose();
                Assert.That(await CaptureFailureAsync(queued), Is.InstanceOf<OperationCanceledException>());
                Assert.That(active.IsCompleted, Is.False);
                Assert.That(_service.IsTransitioning, Is.True);
                Assert.That(ReadServiceField<bool>("_resourcesDisposed"), Is.False);
                completion.TrySetResult();
                Assert.That(await CaptureFailureAsync(active), Is.InstanceOf<OperationCanceledException>());
                Assert.That(_visual.AnimationCount, Is.EqualTo(1));
                Assert.That(_visual.ImmediateCount, Is.EqualTo(immediateCount));
                Assert.That(_blocker.IsBlocking, Is.True);
                Assert.That(_service.IsCovered, Is.True);
                Assert.That(_service.IsTransitioning, Is.False);
                Assert.That(ReadServiceField<bool>("_resourcesDisposed"), Is.True);
                Assert.That(await CaptureFailureAsync(_service.CoverAsync(0f).AsTask()), Is.TypeOf<ObjectDisposedException>());
            }
            finally
            {
                completion.TrySetResult();
                await CaptureFailureAsync(active);
                await CaptureFailureAsync(queued);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        [Timeout(5000)]
        public async Task RevealAsync_WhenPresentationHostDestroyed_DoesNotCommitOrRestore(bool destroyVisual)
        {
            CreateService(true);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _visual.Completion = completion;
            int immediateCount = _visual.ImmediateCount;
            Task run = _service.RevealAsync(1f).AsTask();
            try
            {
                Assert.That(run.IsCompleted, Is.False);
                UnityEngine.Object.DestroyImmediate(destroyVisual ? _visual.gameObject : _blocker.gameObject);
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetResult();
                // Play Mode cancels through the destroy token; Edit Mode has no OnDestroy callback, so the
                // availability check rejects the operation instead. Either way nothing is committed.
                Assert.That(
                    await CaptureFailureAsync(run),
                    Is.InstanceOf<OperationCanceledException>().Or.InstanceOf<InvalidOperationException>());
                Assert.That(_service.IsCovered, Is.True);
                Assert.That(_service.IsTransitioning, Is.False);
                if (destroyVisual)
                {
                    Assert.That(_blocker.IsBlocking, Is.True);
                }
                else
                {
                    Assert.That(_visual.ImmediateCount, Is.EqualTo(immediateCount));
                }
            }
            finally
            {
                completion.TrySetResult();
                await CaptureFailureAsync(run);
            }
        }

        [Test]
        [Timeout(5000)]
        public async Task CoverAsync_WhenRecoveryFails_PreservesPrimaryAndKeepsInputBlocked()
        {
            CreateService(false);
            InvalidOperationException primary = new InvalidOperationException("primary cover failure");
            _visual.CoverException = primary;
            _visual.RevealImmediateException = new InvalidOperationException("secondary recovery failure");
            LogAssert.Expect(LogType.Exception, new Regex("secondary recovery failure"));

            Assert.That(await CaptureFailureAsync(_service.CoverAsync(0f).AsTask()), Is.SameAs(primary));
            Assert.That(_blocker.IsBlocking, Is.True);
            Assert.That(_service.IsCovered, Is.False);
            Assert.That(_service.IsTransitioning, Is.False);

            _visual.CoverException = null;
            _visual.RevealImmediateException = null;
            await _service.RevealAsync(0f);
            Assert.That(_blocker.IsBlocking, Is.False);
        }

        [Test]
        public void SetCoveredImmediate_WhenVisualFails_RestoresPreviousPresentation()
        {
            CreateService(false);
            InvalidOperationException primary = new InvalidOperationException("immediate cover failure");
            _visual.CoverImmediateException = primary;

            Assert.That(Assert.Throws<InvalidOperationException>(() => _service.SetCoveredImmediate()), Is.SameAs(primary));
            Assert.That(_visual.IsCovered, Is.False);
            Assert.That(_blocker.IsBlocking, Is.False);
            Assert.That(_service.IsCovered, Is.False);

            _visual.CoverImmediateException = null;
            _service.SetCoveredImmediate();
            Assert.That(_service.IsCovered, Is.True);
        }

        [Test]
        [Timeout(5000)]
        public async Task Fade_WhenCancelledBeforeCompletion_RestoresInitialAlpha()
        {
            _canvasObject = new GameObject("Fade Test", typeof(RectTransform), typeof(CanvasGroup));
            CanvasGroup group = _canvasObject.GetComponent<CanvasGroup>();
            UnityCanvasGroupFadeTransitionVisual visual = _canvasObject.AddComponent<UnityCanvasGroupFadeTransitionVisual>();
            FieldInfo field = typeof(UnityCanvasGroupFadeTransitionVisual).GetField("canvasGroup", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(visual, group);
            const float initialAlpha = 0.25f;
            group.alpha = initialAlpha;

            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task run = visual.CoverAsync(60f, source.Token).AsTask();
                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    source.Cancel();
                    Assert.That(await CaptureFailureAsync(run), Is.InstanceOf<OperationCanceledException>());
                    Assert.That(group.alpha, Is.EqualTo(initialAlpha));
                }
                finally
                {
                    source.Cancel();
                    await CaptureFailureAsync(run);
                }
            }
        }

        private T ReadServiceField<T>(string name)
        {
            FieldInfo field = typeof(UnityTransitionService).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(_service);
        }

        private static async Task<Exception> CaptureFailureAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                return exception;
            }

            return null;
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
            public UniTaskCompletionSource Completion { get; set; }
            public int AnimationCount { get; private set; }
            public int ImmediateCount { get; private set; }
            public Exception CoverImmediateException { get; set; }
            public Exception RevealImmediateException { get; set; }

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
                ImmediateCount++;
                _isCovered = true;
                if (CoverImmediateException != null)
                {
                    throw CoverImmediateException;
                }
            }

            public override void SetRevealedImmediate()
            {
                ImmediateCount++;
                _isCovered = false;
                if (RevealImmediateException != null)
                {
                    throw RevealImmediateException;
                }
            }

            public override void Validate()
            {
            }

            private async UniTask ExecuteAsync(
                bool covered,
                Exception exception,
                CancellationToken cancellationToken)
            {
                AnimationCount++;
                _isCovered = covered;

                if (exception != null)
                {
                    throw exception;
                }

                if (Completion != null)
                {
                    await Completion.Task;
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
