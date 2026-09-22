using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class SceneDomainTests
    {
        private IApplication _application;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _application = null;
        }

        [Test]
        public void Contracts_WhenConfigured_PreserveValidatedSceneIdentityAndOrder()
        {
            SceneDefinition menu = new SceneDefinition("Menu", "scenes/menu");
            SceneDefinition gameplay =
                new SceneDefinition("Gameplay", "scenes/gameplay", true);
            SceneRegistry registry = new SceneRegistry()
                .Add(menu)
                .Add(gameplay);

            Assert.That(menu.Id, Is.EqualTo("Menu"));
            Assert.That(menu.Asset, Is.EqualTo("scenes/menu"));
            Assert.That(menu.Persistent, Is.False);
            Assert.That(gameplay.Persistent, Is.True);
            Assert.That(registry.Count, Is.EqualTo(2));
            Assert.That(registry.Definitions, Is.EqualTo(new[] { menu, gameplay }));
            Assert.That(registry.Contains("Gameplay"), Is.True);
            Assert.That(registry.Contains("Missing"), Is.False);
            Assert.That(registry.TryGet("Menu", out SceneDefinition found), Is.True);
            Assert.That(found, Is.SameAs(menu));
            Assert.That(registry.TryGet(" ", out found), Is.False);
            Assert.That(found, Is.Null);
            Assert.That(registry.Get("Gameplay"), Is.SameAs(gameplay));

            Assert.That(
                () => registry.Add(new SceneDefinition("Menu", "scenes/other")),
                Throws.InvalidOperationException.With.Message.Contains("Menu"));
            Assert.That(
                () => new SceneDefinition(" Menu", "scenes/menu"),
                Throws.ArgumentException);
        }

        [Test]
        public void RequestBuilder_WhenOptionsAreSelected_BuildsConsistentRequest()
        {
            Progress<float> progress = new Progress<float>();
            SceneRequest request = new SceneRequestBuilder("Gameplay")
                .SetActiveScene()
                .WithProgress(progress)
                .Build();

            Assert.That(request.SceneId, Is.EqualTo("Gameplay"));
            Assert.That(request.ActivateOnLoad, Is.True);
            Assert.That(request.SetActiveScene, Is.True);
            Assert.That(request.Progress, Is.SameAs(progress));
            Assert.That(
                () => new SceneRequest("Gameplay", false, true),
                Throws.ArgumentException);
        }

        [Test]
        public async Task Service_WhenLoadIsRepeated_ReusesThenUnloadsOwnedOperation()
        {
            SceneDefinition definition =
                new SceneDefinition("Gameplay", "scenes/gameplay");
            SceneRegistry registry = new SceneRegistry().Add(definition);
            RecordingSceneOperation operation =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader = new RecordingSceneLoader(operation);
            ISceneService service = CreateService(registry, loader);
            Progress<float> progress = new Progress<float>();
            SceneRequest request = new SceneRequestBuilder("Gameplay")
                .SetActiveScene()
                .WithProgress(progress)
                .Build();

            await service.LoadAsync(request);

            Assert.That(loader.ProgressLoadCount, Is.EqualTo(1));
            Assert.That(loader.LastDefinition, Is.SameAs(definition));
            Assert.That(loader.LastProgress, Is.SameAs(progress));
            Assert.That(service.IsLoaded("Gameplay"), Is.True);
            Assert.That(service.IsContentActivated("Gameplay"), Is.True);
            Assert.That(service.IsInitialized("Gameplay"), Is.True);
            Assert.That(service.IsEntered("Gameplay"), Is.True);
            Assert.That(operation.SetActiveCount, Is.EqualTo(1));

            await service.LoadAsync(request);
            Assert.That(loader.ProgressLoadCount, Is.EqualTo(1));
            Assert.That(service.IsEntered("Gameplay"), Is.True);

            await service.ActivateContentAsync("Gameplay");
            await service.PrepareAsync("Gameplay", true);
            await service.SetAsActiveSceneAsync("Gameplay");
            await service.UnloadAsync("Gameplay");

            Assert.That(operation.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsLoaded("Gameplay"), Is.False);
        }

        [Test]
        public async Task Service_WhenLoadFailsAfterOwnership_CleansOperationAndAllowsRetry()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Gameplay", "scenes/gameplay"));
            RecordingSceneOperation failing =
                new RecordingSceneOperation("Gameplay")
                {
                    EnterException = new InvalidOperationException("enter failed")
                };
            RecordingSceneOperation succeeding =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader =
                new RecordingSceneLoader(failing, succeeding);
            ISceneService service = CreateService(registry, loader);
            SceneRequest request =
                new SceneRequest("Gameplay", true, true);

            Assert.That(
                async () => await service.LoadAsync(request),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(failing.ExitCount, Is.Zero);
            Assert.That(failing.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsLoaded("Gameplay"), Is.False);

            await service.LoadAsync(request);
            Assert.That(service.IsEntered("Gameplay"), Is.True);
            Assert.That(loader.LoadCount, Is.EqualTo(2));
            await service.UnloadAsync("Gameplay");
        }

        [Test]
        public async Task Service_WhenActiveSceneExitFails_RestoresPreviousScene()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Gameplay", "scenes/gameplay"));
            InvalidOperationException exitFailure =
                new InvalidOperationException("exit failed");
            RecordingSceneOperation menu =
                new RecordingSceneOperation("Menu");
            RecordingSceneOperation gameplay =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader =
                new RecordingSceneLoader(menu, gameplay);
            ISceneService service = CreateService(registry, loader);

            await service.LoadAsync(
                new SceneRequest("Menu", true, true));
            menu.ExitException = exitFailure;

            Exception caught = null;
            try
            {
                await service.LoadAsync(
                    new SceneRequest("Gameplay", true, true));
            }
            catch (InvalidOperationException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.SameAs(exitFailure));
            Assert.That(menu.ExitCount, Is.EqualTo(1));
            Assert.That(menu.EnterCount, Is.EqualTo(2));
            Assert.That(menu.IsEntered, Is.True);
            Assert.That(gameplay.SetActiveCount, Is.Zero);
            Assert.That(gameplay.EnterCount, Is.Zero);
            Assert.That(gameplay.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsEntered("Menu"), Is.True);
            Assert.That(service.IsLoaded("Gameplay"), Is.False);

            await _application.ShutdownAsync();
        }

        [Test]
        public void Module_WhenRegistryBecomesOwned_SealsConfiguration()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            SceneModule module = new SceneModule(registry);
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISceneLoader>(
                new RecordingSceneLoader(new RecordingSceneOperation("Menu")));
            builder.Modules.Add(module);
            _application = builder.Build();

            Assert.That(module.Dependencies, Is.Empty);
            Assert.That(
                () => registry.Add(new SceneDefinition("Other", "scenes/other")),
                Throws.InvalidOperationException.With.Message.Contains("sealed"));
            Assert.That(
                () => module.ConfigureServices(null),
                Throws.ArgumentNullException);
        }

        private ISceneService CreateService(
            SceneRegistry registry,
            ISceneLoader loader)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISceneLoader>(loader);
            builder.Modules.Add(new SceneModule(registry));
            _application = builder.Build();
            return _application.Services.GetRequiredService<ISceneService>();
        }

        private sealed class RecordingSceneLoader : IProgressSceneLoader
        {
            private readonly Queue<ISceneOperation> _operations;

            public RecordingSceneLoader(params ISceneOperation[] operations)
            {
                _operations = new Queue<ISceneOperation>(operations);
            }

            public int LoadCount { get; private set; }

            public int ProgressLoadCount { get; private set; }

            public SceneDefinition LastDefinition { get; private set; }

            public IProgress<float> LastProgress { get; private set; }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastDefinition = definition;
                return Task.FromResult(_operations.Dequeue());
            }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                IProgress<float> progress,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                ProgressLoadCount++;
                LastDefinition = definition;
                LastProgress = progress;
                return Task.FromResult(_operations.Dequeue());
            }
        }

        private sealed class RecordingSceneOperation : ISceneOperation
        {
            public RecordingSceneOperation(string sceneId)
            {
                SceneId = sceneId;
            }

            public string SceneId { get; }

            public bool IsContentActivated { get; private set; }

            public bool IsInitialized { get; private set; }

            public bool IsEntered { get; private set; }

            public int ActivateCount { get; private set; }

            public int SetActiveCount { get; private set; }

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public int UnloadCount { get; private set; }

            public Exception EnterException { get; set; }

            public Exception ExitException { get; set; }

            public Task ActivateContentAsync(
                CancellationToken cancellationToken = default)
            {
                ActivateCount++;
                IsContentActivated = true;
                IsInitialized = true;
                return Task.CompletedTask;
            }

            public Task SetAsActiveSceneAsync(
                CancellationToken cancellationToken = default)
            {
                SetActiveCount++;
                return Task.CompletedTask;
            }

            public Task EnterAsync(CancellationToken cancellationToken = default)
            {
                EnterCount++;
                IsInitialized = true;
                if (EnterException != null)
                {
                    throw EnterException;
                }

                IsEntered = true;
                return Task.CompletedTask;
            }

            public Task ExitAsync(CancellationToken cancellationToken = default)
            {
                ExitCount++;
                IsEntered = false;
                IsInitialized = false;
                if (ExitException != null)
                {
                    throw ExitException;
                }
                return Task.CompletedTask;
            }

            public Task UnloadAsync(CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                IsContentActivated = false;
                IsEntered = false;
                IsInitialized = false;
                return Task.CompletedTask;
            }
        }
    }
}
