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
    public sealed partial class SceneDomainTests
    {
        [Test]
        public async Task State_WhenSceneProgresses_ReportsEachStepAndActiveScene()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Gameplay", "scenes/gameplay"));
            RecordingSceneLoader loader = new RecordingSceneLoader(
                new RecordingSceneOperation("Menu"),
                new RecordingSceneOperation("Gameplay"));
            ISceneService service = CreateService(registry, loader);

            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Unloaded));
            Assert.That(service.ActiveSceneId, Is.Null);
            Assert.That(service.LoadedSceneIds, Is.Empty);

            await service.LoadAsync(new SceneRequest("Menu", false, false));
            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Loaded));

            await service.PrepareAsync("Menu", false);
            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Initialized));

            await service.SetAsActiveSceneAsync("Menu");
            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Entered));
            Assert.That(service.ActiveSceneId, Is.EqualTo("Menu"));

            await service.LoadAsync(new SceneRequest("Gameplay", false, false));
            Assert.That(service.LoadedSceneIds, Is.EqualTo(new[] { "Menu", "Gameplay" }));

            await service.UnloadAsync("Menu");
            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Unloaded));
            Assert.That(service.ActiveSceneId, Is.Null);
            Assert.That(service.LoadedSceneIds, Is.EqualTo(new[] { "Gameplay" }));
            Assert.That(() => service.GetState(" "), Throws.ArgumentException);

            await service.UnloadAsync("Gameplay");
        }

        [Test]
        public async Task Events_WhenSceneChanges_ReportTransitionsOnceAndInOrder()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            ISceneService service = CreateService(
                registry,
                new RecordingSceneLoader(new RecordingSceneOperation("Menu")));
            var changes = new List<string>();
            var active = new List<string>();
            service.SceneStateChanged += change =>
                changes.Add($"{change.SceneId}:{change.Previous}>{change.Current}");
            service.ActiveSceneChanged += id => active.Add(id ?? "none");

            await service.LoadAsync(new SceneRequest("Menu", true, true));
            await service.LoadAsync(new SceneRequest("Menu", true, true));
            await service.UnloadAsync("Menu");

            Assert.That(changes, Is.EqualTo(new[] { "Menu:Unloaded>Entered", "Menu:Entered>Unloaded" }));
            Assert.That(active, Is.EqualTo(new[] { "Menu", "none" }));
        }

        [Test]
        public async Task Events_WhenLoadFailsAndIsCleaned_ReportNothingForTheScene()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            RecordingSceneOperation failing = new RecordingSceneOperation("Menu")
            {
                EnterException = new InvalidOperationException("enter failed")
            };
            ISceneService service = CreateService(registry, new RecordingSceneLoader(failing));
            var changes = new List<SceneStateChange>();
            service.SceneStateChanged += changes.Add;

            InvalidOperationException failure = null;
            try
            {
                await service.LoadAsync(new SceneRequest("Menu", true, true));
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);
            Assert.That(changes, Is.Empty);
            Assert.That(service.GetState("Menu"), Is.EqualTo(SceneState.Unloaded));
        }

        [Test]
        public async Task Events_WhenObserverThrows_OtherObserversStillRun()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            ISceneService service = CreateService(
                registry,
                new RecordingSceneLoader(new RecordingSceneOperation("Menu")));
            int received = 0;
            Exception reported = null;
            Action<Exception> previous = UnityArchitect.Core.Async.SafeEventInvoker.DefaultErrorReporter;
            UnityArchitect.Core.Async.SafeEventInvoker.DefaultErrorReporter = exception => reported = exception;

            try
            {
                service.SceneStateChanged += _ => throw new InvalidOperationException("observer failed");
                service.SceneStateChanged += _ => received++;

                await service.LoadAsync(new SceneRequest("Menu", false, false));
                await service.UnloadAsync("Menu");
            }
            finally
            {
                UnityArchitect.Core.Async.SafeEventInvoker.DefaultErrorReporter = previous;
            }

            Assert.That(received, Is.EqualTo(2));
            Assert.That(reported, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public async Task Events_WhenObserverReadsService_DoesNotDeadlock()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            ISceneService service = CreateService(
                registry,
                new RecordingSceneLoader(new RecordingSceneOperation("Menu")));
            SceneState observed = SceneState.Unloaded;
            service.SceneStateChanged += change => observed = service.GetState(change.SceneId);

            await service.LoadAsync(new SceneRequest("Menu", true, false));
            Assert.That(observed, Is.EqualTo(SceneState.Initialized));

            await service.UnloadAsync("Menu");
        }
    }
}
