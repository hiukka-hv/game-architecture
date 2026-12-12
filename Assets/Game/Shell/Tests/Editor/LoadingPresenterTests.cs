using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Localization;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    [Timeout(10000)]
    public sealed class LoadingPresenterTests
    {
        private const string StartupLoadingScenePath =
            "Assets/Game/Shell/Loading/Scenes/Loading.unity";

        private const string NavigationLoadingScenePath =
            "Assets/Game/Shell/Loading/Scenes/NavigationLoading.unity";

        [TestCase(StartupLoadingScenePath)]
        [TestCase(NavigationLoadingScenePath)]
        public void ProgressChanged_UsesLocalizedUiKeyNotTelemetryMessage(
            string scenePath)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);
            LoadingPresenter presenter = null;

            try
            {
                LoadingView view = FindSingle<LoadingView>(scene);
                UnityLocalizedText localizedText =
                    FindSingle<UnityLocalizedText>(scene);
                RecordingFlowHost host = new RecordingFlowHost();
                RecordingProgress progress = new RecordingProgress(
                    0.42f,
                    "internal.step.message");
                presenter = new LoadingPresenter(view, host, progress);

                presenter.Initialize();

                Assert.That(host.Attached, Is.SameAs(presenter));
                Assert.That(
                    localizedText.LocalizationKey,
                    Is.EqualTo("ui.loading.progress"));
                Assert.That(localizedText.ArgumentCount, Is.EqualTo(1));
                Assert.That(
                    FindNamed<Image>(scene, "Fill").fillAmount,
                    Is.EqualTo(0.42f).Within(0.001f));

                progress.Set(0.75f, "another.internal.message");

                Assert.That(
                    localizedText.LocalizationKey,
                    Is.EqualTo("ui.loading.progress"));
                Assert.That(localizedText.ArgumentCount, Is.EqualTo(1));
                Assert.That(
                    FindNamed<Image>(scene, "Fill").fillAmount,
                    Is.EqualTo(0.75f).Within(0.001f));

                presenter.SetProgress(
                    0.9f,
                    "ui.loading.return_menu");

                Assert.That(
                    localizedText.LocalizationKey,
                    Is.EqualTo("ui.loading.return_menu"));
                Assert.That(localizedText.ArgumentCount, Is.EqualTo(1));
            }
            finally
            {
                presenter?.Dispose();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void NavigationLoadingView_ShowAndHide_OwnsIndicatorRotation()
        {
            UnityScene navigation =
                EditorSceneManager.OpenPreviewScene(
                    NavigationLoadingScenePath);

            try
            {
                NavigationLoadingView view =
                    FindSingle<NavigationLoadingView>(navigation);

                view.Show();

                Assert.That(GetField<bool>(view, "_rotationEnabled"), Is.True);

                view.Hide();

                Assert.That(GetField<bool>(view, "_rotationEnabled"), Is.False);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(navigation);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Animation_WhenPreCancelled_DoesNotMutateView(bool show)
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(StartupLoadingScenePath);
            try
            {
                LoadingView view = FindSingle<LoadingView>(scene);
                if (show)
                {
                    view.Hide();
                }
                else
                {
                    view.Show();
                }

                using (CancellationTokenSource source = new CancellationTokenSource())
                {
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() =>
                        show ? view.ShowAsync(source.Token).AsTask() : view.HideAsync(source.Token).AsTask());
                }

                AssertLoadingState(view, !show);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Animation_WhenDurationInvalid_RejectsBeforeMutation(bool show)
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(StartupLoadingScenePath);
            try
            {
                LoadingView view = FindSingle<LoadingView>(scene);
                if (show)
                {
                    view.Hide();
                }
                else
                {
                    view.Show();
                }

                SetDuration(view, show, float.NaN);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() =>
                    show ? view.ShowAsync().AsTask() : view.HideAsync().AsTask());
                AssertLoadingState(view, !show);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Dispose_DuringLoadingAnimation_PreventsStaleRecovery(bool show)
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(StartupLoadingScenePath);
            LoadingPresenter presenter = null;
            Task animation = null;
            try
            {
                LoadingView view = FindSingle<LoadingView>(scene);
                RecordingFlowHost host = new RecordingFlowHost();
                RecordingProgress progress = new RecordingProgress(0.4f, "internal.step");
                presenter = new LoadingPresenter(view, host, progress);
                presenter.Initialize();
                if (!show)
                {
                    view.Show();
                }

                SetDuration(view, show, 60f);
                animation = (show ? presenter.ShowAsync() : presenter.HideAsync()).AsTask();
                Assert.That(animation.IsCompleted, Is.False);
                CancellationTokenSource lifetime = GetField<CancellationTokenSource>(presenter, "_lifetimeSource");

                presenter.Dispose();
                Assert.That(host.Attached, Is.Null);
                AssertLoadingState(view, false);
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => animation);
                AssertLoadingState(view, false);
                Assert.That(() => { _ = lifetime.Token; }, Throws.TypeOf<ObjectDisposedException>());
                await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => presenter.ShowAsync().AsTask());
                progress.Set(0.9f, "late.progress");
                presenter.SetProgress(0.9f);
                AssertLoadingState(view, false);
            }
            finally
            {
                presenter?.Dispose();
                if (animation != null)
                {
                    try
                    {
                        await animation;
                    }
                    catch (Exception)
                    {
                    }
                }

                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void NavigationLoadingView_WhenDisabled_DoesNotRotateAndHideClearsOwnership()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(NavigationLoadingScenePath);
            try
            {
                NavigationLoadingView view = FindSingle<NavigationLoadingView>(scene);
                view.Show();
                view.enabled = false;
                Quaternion rotation = view.IndicatorTransform.localRotation;
                MethodInfo update = typeof(NavigationLoadingView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(update, Is.Not.Null);
                update.Invoke(view, null);
                Assert.That(view.IndicatorTransform.localRotation, Is.EqualTo(rotation));
                view.Hide();
                Assert.That(GetField<bool>(view, "_rotationEnabled"), Is.False);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ProgressChanged_FromWorker_CoalescesAndRechecksLifetime(bool disposeBeforeDelivery)
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(StartupLoadingScenePath);
            LoadingPresenter presenter = null;
            try
            {
                LoadingView view = FindSingle<LoadingView>(scene);
                Image fill = FindNamed<Image>(scene, "Fill");
                RecordingProgress progress = new RecordingProgress(0.2f, "initial");
                RecordingFlowHost host = new RecordingFlowHost();
                presenter = new LoadingPresenter(view, host, progress);

                QueuedProgressContext context = new QueuedProgressContext();
                SynchronizationContext previous = SynchronizationContext.Current;
                try
                {
                    SynchronizationContext.SetSynchronizationContext(context);
                    presenter.Initialize();
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previous);
                }

                await Task.Run(() =>
                {
                    progress.Set(0.4f, "worker");
                    progress.Set(0.8f, "latest");
                });

                Assert.That(context.Count, Is.EqualTo(1));
                Assert.That(fill.fillAmount, Is.EqualTo(0.2f).Within(0.001f));

                if (disposeBeforeDelivery)
                {
                    presenter.Dispose();
                }

                float beforeDelivery = fill.fillAmount;
                context.Drain();
                Assert.That(fill.fillAmount, Is.EqualTo(disposeBeforeDelivery ? beforeDelivery : 0.8f).Within(0.001f));
                Assert.That(context.Count, Is.Zero);
            }
            finally
            {
                presenter?.Dispose();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private sealed class QueuedProgressContext : SynchronizationContext
        {
            private readonly Queue<Action> _callbacks = new Queue<Action>();

            public int Count => _callbacks.Count;

            public override void Post(SendOrPostCallback callback, object state)
            {
                _callbacks.Enqueue(() => callback(state));
            }

            public void Drain()
            {
                while (_callbacks.Count > 0)
                {
                    _callbacks.Dequeue()();
                }
            }
        }

        private static void SetDuration(LoadingView view, bool show, float duration)
        {
            FieldInfo field = typeof(LoadingView).GetField(show ? "showDuration" : "hideDuration", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(view, duration);
        }

        private static void AssertLoadingState(LoadingView view, bool visible)
        {
            FieldInfo field = typeof(LoadingView).GetField("canvasGroup", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            CanvasGroup canvas = (CanvasGroup)field.GetValue(view);
            Assert.That(view.gameObject.activeSelf, Is.EqualTo(visible));
            Assert.That(view.IsVisible, Is.EqualTo(visible));
            Assert.That(canvas.alpha, Is.EqualTo(visible ? 1f : 0f));
            Assert.That(canvas.blocksRaycasts, Is.EqualTo(visible));
            Assert.That(canvas.interactable, Is.False);
        }

        [Test]
        public void LoadingScenes_WhenImported_HaveDistinctPresentationProfiles()
        {
            UnityScene startup =
                EditorSceneManager.OpenPreviewScene(
                    StartupLoadingScenePath);
            UnityScene navigation =
                EditorSceneManager.OpenPreviewScene(
                    NavigationLoadingScenePath);

            try
            {
                StartupLoadingView startupView =
                    FindSingle<StartupLoadingView>(startup);
                NavigationLoadingView navigationView =
                    FindSingle<NavigationLoadingView>(navigation);

                Assert.That(startupView, Is.Not.Null);
                Assert.That(
                    navigationView.IndicatorTransform,
                    Is.Not.Null);
                Assert.That(navigationView.RotationSpeed, Is.GreaterThan(0f));
                Assert.That(
                    FindNamed<Image>(startup, "Background").color,
                    Is.Not.EqualTo(
                        FindNamed<Image>(navigation, "Background").color));
                Assert.That(
                    FindNamed<RectTransform>(startup, "Brand")
                        .sizeDelta.x,
                    Is.GreaterThan(
                        FindNamed<RectTransform>(navigation, "Indicator")
                            .sizeDelta.x));
                Assert.That(
                    FindNamed<Image>(startup, "Fill").type,
                    Is.EqualTo(Image.Type.Filled));
                Assert.That(
                    FindNamed<Image>(navigation, "Fill").type,
                    Is.EqualTo(Image.Type.Filled));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(navigation);
                EditorSceneManager.ClosePreviewScene(startup);
            }
        }

        private static T FindSingle<T>(UnityScene scene)
            where T : Component
        {
            T[] components = scene
                .GetRootGameObjects()
                .SelectMany(root =>
                    root.GetComponentsInChildren<T>(true))
                .ToArray();
            Assert.That(components, Has.Length.EqualTo(1));
            return components[0];
        }

        private static T FindNamed<T>(
            UnityScene scene,
            string objectName)
            where T : Component
        {
            T component = scene
                .GetRootGameObjects()
                .SelectMany(root =>
                    root.GetComponentsInChildren<T>(true))
                .SingleOrDefault(value => value.name == objectName);
            Assert.That(
                component,
                Is.Not.Null,
                $"Missing {typeof(T).Name} named '{objectName}'.");
            return component;
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target
                .GetType()
                .GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }

        private sealed class RecordingFlowHost : ILoadingFlowHost
        {
            public ILoadingPresentation Attached { get; private set; }

            public void Attach(ILoadingPresentation presentation)
            {
                Attached = presentation;
            }

            public void Detach(ILoadingPresentation presentation)
            {
                if (ReferenceEquals(Attached, presentation))
                {
                    Attached = null;
                }
            }
        }

        private sealed class RecordingProgress : IGameFlowProgress
        {
            private GameFlowDisplayProgressSnapshot _snapshot;

            public RecordingProgress(float progress, string message)
            {
                _snapshot = CreateSnapshot(progress, message);
            }

            public event Action Changed;

            public GameFlowDisplayProgressSnapshot GetDisplaySnapshot() =>
                _snapshot;

            public GameFlowProgressSnapshot GetSnapshot() => null;

            public void Set(float progress, string message)
            {
                _snapshot = CreateSnapshot(progress, message);
                Changed?.Invoke();
            }

            private static GameFlowDisplayProgressSnapshot CreateSnapshot(
                float progress,
                string message)
            {
                return (GameFlowDisplayProgressSnapshot)Activator.CreateInstance(
                    typeof(GameFlowDisplayProgressSnapshot),
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new object[] { progress, "phase / step", message },
                    null);
            }
        }
    }
}
