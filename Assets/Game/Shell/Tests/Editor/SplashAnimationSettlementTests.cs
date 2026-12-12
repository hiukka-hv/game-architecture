using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    [Timeout(10000)]
    public sealed class SplashAnimationSettlementTests
    {
        [Test]
        public async Task RunAsync_WhenSuccessful_AwaitsAllThreeBranches()
        {
            UniTaskCompletionSource background = new UniTaskCompletionSource();
            UniTaskCompletionSource icon = new UniTaskCompletionSource();
            UniTaskCompletionSource name = new UniTaskCompletionSource();
            int calls = 0;
            Task run = SplashAnimationExecution.RunAsync(token =>
            {
                calls++;
                return background.Task;
            }, token =>
            {
                calls++;
                return icon.Task;
            }, token =>
            {
                calls++;
                return name.Task;
            }, default).AsTask();

            try
            {
                Assert.That(calls, Is.EqualTo(3));
                background.TrySetResult();
                icon.TrySetResult();
                Assert.That(run.IsCompleted, Is.False);
                name.TrySetResult();
                await run;
            }
            finally
            {
                background.TrySetResult();
                icon.TrySetResult();
                name.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task RunAsync_WhenBranchFails_CancelsAndRetainsPeers(int failedIndex)
        {
            UniTaskCompletionSource[] branches =
            {
                new UniTaskCompletionSource(), new UniTaskCompletionSource(), new UniTaskCompletionSource()
            };
            CancellationToken[] tokens = new CancellationToken[branches.Length];
            InvalidOperationException failure = new InvalidOperationException("animation branch failure");
            Task run = SplashAnimationExecution.RunAsync(token => Start(0, token),
                token => Start(1, token), token => Start(2, token), default).AsTask();

            UniTask Start(int index, CancellationToken token)
            {
                tokens[index] = token;
                return branches[index].Task;
            }

            try
            {
                branches[failedIndex].TrySetException(failure);
                foreach (CancellationToken token in tokens)
                {
                    Assert.That(token.IsCancellationRequested, Is.True);
                }

                Assert.That(run.IsCompleted, Is.False);
                foreach (UniTaskCompletionSource branch in branches)
                {
                    branch.TrySetResult();
                }

                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(failure));
            }
            finally
            {
                foreach (UniTaskCompletionSource branch in branches)
                {
                    branch.TrySetResult();
                }

                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task RunAsync_WhenFirstBranchThrowsSynchronously_DoesNotAdmitPeers()
        {
            InvalidOperationException failure = new InvalidOperationException("synchronous animation failure");
            int peerCalls = 0;
            UniTask Peer(CancellationToken token)
            {
                peerCalls++;
                return UniTask.CompletedTask;
            }

            InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() =>
                SplashAnimationExecution.RunAsync(token => throw failure, Peer, Peer, default).AsTask());
            Assert.That(actual, Is.SameAs(failure));
            Assert.That(peerCalls, Is.Zero);
        }

        [Test]
        public async Task RunAsync_WhenMultipleBranchesFail_PreservesConfiguredPriority()
        {
            UniTaskCompletionSource background = new UniTaskCompletionSource();
            UniTaskCompletionSource icon = new UniTaskCompletionSource();
            UniTaskCompletionSource name = new UniTaskCompletionSource();
            InvalidOperationException primary = new InvalidOperationException("background failure");
            Task run = SplashAnimationExecution.RunAsync(token => background.Task, token => icon.Task, token => name.Task, default).AsTask();
            try
            {
                name.TrySetException(new InvalidOperationException("name failure"));
                icon.TrySetException(new InvalidOperationException("icon failure"));
                Assert.That(run.IsCompleted, Is.False);
                LogAssert.Expect(LogType.Exception, new Regex("icon failure"));
                LogAssert.Expect(LogType.Exception, new Regex("name failure"));
                background.TrySetException(primary);

                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(primary));
            }
            finally
            {
                background.TrySetResult();
                icon.TrySetResult();
                name.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task RunAsync_WhenOwnerCancels_AwaitsAllAndPreservesOwnerCancellation()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                UniTaskCompletionSource background = new UniTaskCompletionSource();
                UniTaskCompletionSource icon = new UniTaskCompletionSource();
                UniTaskCompletionSource name = new UniTaskCompletionSource();
                Task run = SplashAnimationExecution.RunAsync(
                    token => background.Task, token => icon.Task, token => name.Task, source.Token).AsTask();
                try
                {
                    source.Cancel();
                    background.TrySetResult();
                    icon.TrySetResult();
                    Assert.That(run.IsCompleted, Is.False);
                    LogAssert.Expect(LogType.Exception, new Regex("late name failure"));
                    name.TrySetException(new InvalidOperationException("late name failure"));

                    OperationCanceledException actual = await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                    Assert.That(actual.CancellationToken, Is.EqualTo(source.Token));
                }
                finally
                {
                    background.TrySetResult();
                    icon.TrySetResult();
                    name.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenPeerCancellationCallbackThrows_PreservesPrimaryFailure()
        {
            UniTaskCompletionSource background = new UniTaskCompletionSource();
            UniTaskCompletionSource icon = new UniTaskCompletionSource();
            UniTaskCompletionSource name = new UniTaskCompletionSource();
            InvalidOperationException primary = new InvalidOperationException("background failure");
            CancellationTokenRegistration registration = default;
            Task run = SplashAnimationExecution.RunAsync(token => background.Task, token =>
            {
                registration = token.Register(() => throw new InvalidOperationException("peer callback failure"));
                return icon.Task;
            }, token => name.Task, default).AsTask();

            try
            {
                background.TrySetException(primary);
                icon.TrySetResult();
                Assert.That(run.IsCompleted, Is.False);
                LogAssert.Expect(LogType.Exception, new Regex("peer callback failure"));
                name.TrySetResult();
                Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run), Is.SameAs(primary));
            }
            finally
            {
                background.TrySetResult();
                icon.TrySetResult();
                name.TrySetResult();
                await ObserveCompletionAsync(run);
                registration.Dispose();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Animation_WhenZeroDuration_CommitsExpectedVisualState(bool entering)
        {
            using (ViewFixture fixture = new ViewFixture())
            {
                if (entering)
                {
                    await fixture.View.PlayEnterAsync().AsTask();
                }
                else
                {
                    fixture.View.Show();
                    await fixture.View.PlayExitAsync().AsTask();
                }

                fixture.AssertVisualState(entering);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Animation_WhenPreCancelled_DoesNotMutateVisualState(bool entering)
        {
            using (ViewFixture fixture = new ViewFixture())
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                if (!entering)
                {
                    fixture.View.Show();
                }

                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() =>
                    entering ? fixture.View.PlayEnterAsync(source.Token).AsTask() : fixture.View.PlayExitAsync(source.Token).AsTask());
                fixture.AssertVisualState(!entering);
            }
        }

        [Test]
        public async Task PlayExit_WhenCancelledDuringAnimation_RestoresVisibleState()
        {
            using (ViewFixture fixture = new ViewFixture())
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                fixture.View.Show();
                fixture.SetFloat("backgroundExitDuration", 60f);
                Task run = fixture.View.PlayExitAsync(source.Token).AsTask();
                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                    fixture.AssertVisualState(true);
                }
                finally
                {
                    source.Cancel();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task PlayExit_WhenRecoveryAlsoFails_PreservesCancellation()
        {
            using (ViewFixture fixture = new ViewFixture())
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                fixture.View.Show();
                fixture.SetFloat("backgroundExitDuration", 60f);
                Task run = fixture.View.PlayExitAsync(source.Token).AsTask();
                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    fixture.ClearReference("nameText");
                    LogAssert.Expect(LogType.Exception, new Regex("NullReferenceException"));
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                }
                finally
                {
                    source.Cancel();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [TestCase("iconEnterDelay", float.MaxValue, true)]
        [TestCase("iconEnterDelay", float.Epsilon, true)]
        [TestCase("nameEnterDelay", float.MaxValue, true)]
        [TestCase("nameEnterDelay", float.Epsilon, true)]
        [TestCase("iconExitDelay", float.MaxValue, false)]
        [TestCase("iconExitDelay", float.Epsilon, false)]
        [TestCase("nameExitDelay", float.MaxValue, false)]
        [TestCase("nameExitDelay", float.Epsilon, false)]
        public async Task Animation_WhenDelayIsNotRepresentable_RejectsBeforeMutation(string fieldName, float value, bool entering)
        {
            using (ViewFixture fixture = new ViewFixture())
            {
                if (!entering)
                {
                    fixture.View.Show();
                }

                fixture.SetFloat(fieldName, value);
                InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() =>
                    entering ? fixture.View.PlayEnterAsync().AsTask() : fixture.View.PlayExitAsync().AsTask());
                Assert.That(actual.Message, Does.Contain(fieldName).And.Contain("TimeSpan"));
                if (value == float.MaxValue)
                {
                    Assert.That(actual.InnerException, Is.TypeOf<OverflowException>());
                }

                fixture.AssertVisualState(!entering);
            }
        }

        [TestCase("backgroundEnterDuration", float.NaN, true)]
        [TestCase("nameExitScale", -1f, false)]
        public async Task Animation_WhenConfigurationInvalid_RejectsBeforeMutation(string fieldName, float value, bool entering)
        {
            using (ViewFixture fixture = new ViewFixture())
            {
                if (!entering)
                {
                    fixture.View.Show();
                }

                fixture.SetFloat(fieldName, value);
                InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() =>
                    entering ? fixture.View.PlayEnterAsync().AsTask() : fixture.View.PlayExitAsync().AsTask());
                Assert.That(actual.Message, Does.Contain(fieldName));
                fixture.AssertVisualState(!entering);
            }
        }

        private static async Task ObserveCompletionAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception)
            {
                // Assertions own the expected outcome; cleanup only awaits settlement.
            }
        }

        internal sealed class ViewFixture : IDisposable
        {
            private readonly GameObject _root;
            private readonly CanvasGroup _canvas;
            private readonly Component _icon;
            private readonly Component _name;
            public SplashView View { get; }

            public ViewFixture()
            {
                _root = new GameObject("Splash Animation Test", typeof(RectTransform));
                _root.SetActive(false);
                View = _root.AddComponent<SplashView>();
                _canvas = _root.AddComponent<CanvasGroup>();
                _icon = CreateGraphic("UnityEngine.UI.Image, UnityEngine.UI");
                _name = CreateGraphic("TMPro.TextMeshProUGUI, Unity.TextMeshPro");

                using (SerializedObject serialized = new SerializedObject(View))
                {
                    serialized.FindProperty("canvasGroup").objectReferenceValue = _canvas;
                    serialized.FindProperty("iconImage").objectReferenceValue = _icon;
                    serialized.FindProperty("nameText").objectReferenceValue = _name;
                    serialized.FindProperty("iconTransform").objectReferenceValue = _icon.transform;
                    serialized.FindProperty("nameTransform").objectReferenceValue = _name.transform;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                View.Hide();
            }

            private Component CreateGraphic(string qualifiedType)
            {
                Type type = Type.GetType(qualifiedType, true);
                GameObject child = new GameObject(type.Name, typeof(RectTransform));
                child.transform.SetParent(_root.transform, false);
                return child.AddComponent(type);
            }

            public void SetFloat(string fieldName, float value)
            {
                FieldInfo field = typeof(SplashView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null);
                field.SetValue(View, value);
            }

            public void ClearReference(string fieldName)
            {
                FieldInfo field = typeof(SplashView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null);
                field.SetValue(View, null);
            }

            public void AssertVisualState(bool visible)
            {
                float alpha = visible ? 1f : 0f;
                Assert.That(_root.activeSelf, Is.EqualTo(visible));
                Assert.That(View.IsVisible, Is.EqualTo(visible));
                Assert.That(_canvas.alpha, Is.EqualTo(alpha));
                Assert.That(_canvas.blocksRaycasts, Is.EqualTo(visible));
                Assert.That(_canvas.interactable, Is.False);
                Assert.That(_icon.GetComponent<CanvasRenderer>().GetAlpha(), Is.EqualTo(alpha));
                Assert.That(_name.GetComponent<CanvasRenderer>().GetAlpha(), Is.EqualTo(alpha));
                if (visible)
                {
                    Assert.That(_icon.transform.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(_name.transform.localScale, Is.EqualTo(Vector3.one));
                }
            }

            public void Dispose()
            {
                Object.DestroyImmediate(_root);
            }
        }
    }
}
