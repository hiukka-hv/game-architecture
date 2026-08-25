using System;
using System.Linq;
using System.Reflection;
using System.Threading;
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
    public sealed class LoadingPresenterTests
    {
        private const string StartupLoadingScenePath =
            "Assets/Game/Scenes/Application/Loading.unity";

        private const string NavigationLoadingScenePath =
            "Assets/Game/Scenes/Application/NavigationLoading.unity";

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

                Assert.That(
                    GetField<CancellationTokenSource>(
                        view,
                        "_rotationCancellation"),
                    Is.Not.Null);

                view.Hide();

                Assert.That(
                    GetField<CancellationTokenSource>(
                        view,
                        "_rotationCancellation"),
                    Is.Null);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(navigation);
            }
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
