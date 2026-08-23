using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowSceneContractTests
    {
        private readonly List<UnityEngine.Object> _createdObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _createdObjects[index]);
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Extensions_WhenInputIsNull_RejectBeforeDelegation()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService();
            GameScene scene = CreateScene("Menu");

            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.IsLoaded(null, scene));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.IsLoaded(
                    sceneService,
                    null));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.IsInitialized(null, scene));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.IsInitialized(
                    sceneService,
                    null));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.LoadAsync(null, scene));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.LoadAsync(
                    sceneService,
                    null));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.LoadAsync(
                    null,
                    scene,
                    false,
                    false,
                    new ProgressProbe()));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.LoadAsync(
                    sceneService,
                    null,
                    false,
                    false,
                    new ProgressProbe()));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.PrepareAsync(
                    null,
                    scene,
                    false));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.PrepareAsync(
                    sceneService,
                    null,
                    false));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.UnloadAsync(null, scene));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.UnloadAsync(
                    sceneService,
                    null));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.SetAsActiveSceneAsync(
                    null,
                    scene));
            Assert.Throws<ArgumentNullException>(
                () => GameSceneServiceExtensions.SetAsActiveSceneAsync(
                    sceneService,
                    null));

            Assert.That(sceneService.Calls, Is.Empty);
        }

        [Test]
        public async Task LoadAsync_WhenOptionsAreProvided_BuildsExactRequest()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService();
            GameScene scene = CreateScene("Gameplay");
            ProgressProbe progress = new ProgressProbe();
            using (CancellationTokenSource source =
                   new CancellationTokenSource())
            {
                await sceneService.LoadAsync(
                    scene,
                    false,
                    true,
                    progress,
                    source.Token);

                Assert.That(
                    sceneService.Calls,
                    Is.EqualTo(new[] { "Load:Gameplay" }));
                Assert.That(
                    sceneService.LastLoadRequest.SceneId,
                    Is.EqualTo("Gameplay"));
                Assert.That(
                    sceneService.LastLoadRequest.ActivateOnLoad,
                    Is.True);
                Assert.That(
                    sceneService.LastLoadRequest.SetActiveScene,
                    Is.True);
                Assert.That(
                    sceneService.LastLoadRequest.Progress,
                    Is.SameAs(progress));
                Assert.That(sceneService.LastToken, Is.EqualTo(source.Token));
            }
        }

        [Test]
        public async Task Extensions_WhenInvoked_RouteSceneIdentityAndCancellation()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService
                {
                    Loaded = true,
                    Initialized = true
                };
            GameScene scene = CreateScene("Menu");
            using (CancellationTokenSource source =
                   new CancellationTokenSource())
            {
                Assert.That(sceneService.IsLoaded(scene), Is.True);
                Assert.That(sceneService.IsInitialized(scene), Is.True);
                await sceneService.PrepareAsync(
                    scene,
                    true,
                    source.Token);
                await sceneService.UnloadAsync(scene, source.Token);
                await sceneService.SetAsActiveSceneAsync(
                    scene,
                    source.Token);

                Assert.That(
                    sceneService.Calls,
                    Is.EqualTo(
                        new[]
                        {
                            "IsLoaded:Menu",
                            "IsInitialized:Menu",
                            "Prepare:Menu:True",
                            "Unload:Menu",
                            "SetActive:Menu"
                        }));
                Assert.That(sceneService.LastToken, Is.EqualTo(source.Token));
            }
        }

        [Test]
        public void SceneSteps_WhenSceneIsMissingOrInvalid_RejectValidation()
        {
            GameFlowStep[] steps =
            {
                CreateAsset<LoadSceneGameFlowStep>(),
                CreateAsset<PrepareSceneGameFlowStep>(),
                CreateAsset<UnloadSceneGameFlowStep>()
            };

            for (int index = 0; index < steps.Length; index++)
            {
                Assert.Throws<InvalidOperationException>(steps[index].Validate);
            }

            GameScene invalidScene = CreateAsset<GameScene>();
            SetField(invalidScene, "id", "Invalid");

            for (int index = 0; index < steps.Length; index++)
            {
                SetField(steps[index], "scene", invalidScene);
                Assert.Throws<InvalidOperationException>(steps[index].Validate);
            }

            GameScene validScene = CreateScene("Valid");

            for (int index = 0; index < steps.Length; index++)
            {
                SetField(steps[index], "scene", validScene);
                Assert.DoesNotThrow(steps[index].Validate);
            }
        }

        [Test]
        public async Task LoadStep_WhenFlowRuns_DelegatesRequestAndProgress()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService
                {
                    LoadProgress = 0.4f
                };
            LoadSceneGameFlowStep step =
                CreateAsset<LoadSceneGameFlowStep>();
            step.name = "LoadGameplay";
            SetField(step, "scene", CreateScene("Gameplay"));
            SetField(step, "activateOnLoad", false);
            SetField(step, "setAsActiveScene", true);

            using (IApplication application =
                   BuildApplication(sceneService, step))
            {
                IGameFlowProgress progress = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                GameFlowProgressSnapshot observed = null;
                Action captureProgress = () =>
                {
                    GameFlowProgressSnapshot snapshot =
                        progress.GetSnapshot();

                    if (snapshot.CurrentMessage == "Loading Gameplay" &&
                        snapshot.Entries.Count == 1 &&
                        Math.Abs(snapshot.Entries[0].Progress - 0.4f) < 0.001f)
                    {
                        observed = snapshot;
                    }
                };
                progress.Changed += captureProgress;

                try
                {
                    await application.Services
                        .GetRequiredService<IGameFlow>()
                        .RunAsync()
                        .AsTask();
                }
                finally
                {
                    progress.Changed -= captureProgress;
                }

                Assert.That(observed, Is.Not.Null);
                Assert.That(
                    sceneService.Calls,
                    Is.EqualTo(new[] { "Load:Gameplay" }));
                Assert.That(
                    sceneService.LastLoadRequest.ActivateOnLoad,
                    Is.True);
                Assert.That(
                    sceneService.LastLoadRequest.SetActiveScene,
                    Is.True);
            }
        }

        [Test]
        public async Task PrepareAndUnloadSteps_WhenFlowRuns_DelegateInOrder()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService
                {
                    Loaded = true
                };
            GameScene scene = CreateScene("Gameplay");
            PrepareSceneGameFlowStep prepare =
                CreateAsset<PrepareSceneGameFlowStep>();
            UnloadSceneGameFlowStep unload =
                CreateAsset<UnloadSceneGameFlowStep>();
            prepare.name = "PrepareGameplay";
            unload.name = "UnloadGameplay";
            SetField(prepare, "scene", scene);
            SetField(prepare, "setAsActiveScene", true);
            SetField(unload, "scene", scene);

            using (IApplication application =
                   BuildApplication(sceneService, prepare, unload))
            {
                await application.Services
                    .GetRequiredService<IGameFlow>()
                    .RunAsync()
                    .AsTask();

                Assert.That(
                    sceneService.Calls,
                    Is.EqualTo(
                        new[]
                        {
                            "Prepare:Gameplay:True",
                            "IsLoaded:Gameplay",
                            "Unload:Gameplay"
                        }));
            }
        }

        [Test]
        public async Task UnloadStep_WhenSceneIsNotLoaded_SkipsUnload()
        {
            RecordingSceneService sceneService =
                new RecordingSceneService();
            UnloadSceneGameFlowStep step =
                CreateAsset<UnloadSceneGameFlowStep>();
            step.name = "UnloadMenu";
            SetField(step, "scene", CreateScene("Menu"));

            using (IApplication application =
                   BuildApplication(sceneService, step))
            {
                await application.Services
                    .GetRequiredService<IGameFlow>()
                    .RunAsync()
                    .AsTask();

                Assert.That(
                    sceneService.Calls,
                    Is.EqualTo(new[] { "IsLoaded:Menu" }));
            }
        }

        private IApplication BuildApplication(
            ISceneService sceneService,
            params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(
                phase,
                "executionMode",
                GameFlowExecutionMode.Sequential);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline =
                CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(sceneService);
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private GameScene CreateScene(
            string id)
        {
            GameScene scene = CreateAsset<GameScene>();
            SetField(scene, "id", id);
            SetField(scene, "address", $"scenes/{id.ToLowerInvariant()}");
            return scene;
        }

        private TAsset CreateAsset<TAsset>()
            where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(
                field,
                Is.Not.Null,
                $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class ProgressProbe : IProgress<float>
        {
            public void Report(
                float value)
            {
            }
        }

        private sealed class RecordingSceneService : ISceneService
        {
            public List<string> Calls { get; } =
                new List<string>();

            public bool Loaded { get; set; }

            public bool Initialized { get; set; }

            public float? LoadProgress { get; set; }

            public SceneRequest LastLoadRequest { get; private set; }

            public CancellationToken LastToken { get; private set; }

            public bool IsLoaded(
                string sceneId)
            {
                Calls.Add($"IsLoaded:{sceneId}");
                return Loaded;
            }

            public bool IsContentActivated(
                string sceneId)
            {
                Calls.Add($"IsContentActivated:{sceneId}");
                return false;
            }

            public bool IsInitialized(
                string sceneId)
            {
                Calls.Add($"IsInitialized:{sceneId}");
                return Initialized;
            }

            public bool IsEntered(
                string sceneId)
            {
                Calls.Add($"IsEntered:{sceneId}");
                return false;
            }

            public Task LoadAsync(
                SceneRequest request,
                CancellationToken cancellationToken = default)
            {
                LastLoadRequest = request;
                LastToken = cancellationToken;
                Calls.Add($"Load:{request.SceneId}");

                if (LoadProgress.HasValue)
                {
                    request.Progress?.Report(LoadProgress.Value);
                }

                return Task.CompletedTask;
            }

            public Task ActivateContentAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                LastToken = cancellationToken;
                Calls.Add($"Activate:{sceneId}");
                return Task.CompletedTask;
            }

            public Task SetAsActiveSceneAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                LastToken = cancellationToken;
                Calls.Add($"SetActive:{sceneId}");
                return Task.CompletedTask;
            }

            public Task PrepareAsync(
                string sceneId,
                bool setAsActiveScene,
                CancellationToken cancellationToken = default)
            {
                LastToken = cancellationToken;
                Calls.Add($"Prepare:{sceneId}:{setAsActiveScene}");
                return Task.CompletedTask;
            }

            public Task UnloadAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                LastToken = cancellationToken;
                Calls.Add($"Unload:{sceneId}");
                return Task.CompletedTask;
            }
        }
    }
}
