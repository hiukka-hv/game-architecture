using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayLevelModeTests
    {
        [Test]
        public async Task Tutorial_StartSignalCarriesTheLevelAndTheEndStopsATutorialStillRunning()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var tutorials = new TutorialService(new TransientTutorialProgressStore());
            var raised = new List<string>();
            tutorials.Register(new TutorialDefinition("intro", new SignalCondition("level.start", "1"), new[]
            {
                new TutorialStep("0", "text", null, null, TutorialInputPolicy.BlockAll, false, 0.0,
                    new TapAnywhereCondition()),
            }));
            new LevelTutorialSignals(tutorials, new LevelTutorialSettings("level.start", "level.end", true))
                .Attach(flow);

            await flow.StartAsync(First);
            raised.Add(tutorials.CurrentTutorialId);
            mode.Session.ReportLose();
            raised.Add(tutorials.CurrentTutorialId);
            await flow.RetryAsync();
            raised.Add(tutorials.CurrentTutorialId);
            await flow.ExitAsync();

            Assert.That(raised, Is.EqualTo(new[] { "intro", null, "intro" }),
                "the level starts it, the loss stops it unsaved, the retry starts it again");
        }

        [Test]
        public async Task Tutorial_StartWaitsUntilTheModesOpeningIsOver()
        {
            var mode = new RecordingMode { Opening = true };
            GameplayLevelFlow flow = CreateFlow(mode);
            var tutorials = new TutorialService(new TransientTutorialProgressStore());
            tutorials.Register(new TutorialDefinition("intro", new SignalCondition("level.start", "1"), new[]
            {
                new TutorialStep("0", "text", null, null, TutorialInputPolicy.BlockAll, false, 0.0,
                    new TapAnywhereCondition()),
            }));
            new LevelTutorialSignals(tutorials, new LevelTutorialSettings("level.start", "level.end", false))
                .Attach(flow);

            await flow.StartAsync(First);
            await Task.Yield();
            Assert.That(tutorials.CurrentTutorialId, Is.Null, "the board is still arriving");

            mode.Opening = false;
            for (int frame = 0; frame < 5 && tutorials.CurrentTutorialId == null; frame++)
            {
                await Task.Yield();
            }

            Assert.That(tutorials.CurrentTutorialId, Is.EqualTo("intro"));
            await flow.ExitAsync();
        }

        [Test]
        public async Task Tutorial_StartWaitsForTheRouteTransitionAndIsDroppedWhenTheLevelEndsFirst()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var tutorials = new TutorialService(new TransientTutorialProgressStore());
            tutorials.Register(new TutorialDefinition("intro", new SignalCondition("level.start", "1"), new[]
            {
                new TutorialStep("0", "text", null, null, TutorialInputPolicy.BlockAll, false, 0.0,
                    new TapAnywhereCondition()),
            }));
            bool transitioning = true;
            new LevelTutorialSignals(tutorials, new LevelTutorialSettings("level.start", "level.end", false),
                () => transitioning).Attach(flow);

            await flow.StartAsync(First);
            await Task.Yield();
            Assert.That(tutorials.CurrentTutorialId, Is.Null, "the loading screen still covers the level");

            transitioning = false;
            for (int frame = 0; frame < 5 && tutorials.CurrentTutorialId == null; frame++)
            {
                await Task.Yield();
            }

            Assert.That(tutorials.CurrentTutorialId, Is.EqualTo("intro"));
            tutorials.Stop();

            transitioning = true;
            await flow.RetryAsync();
            mode.Session.ReportLose();
            transitioning = false;
            for (int frame = 0; frame < 5; frame++)
            {
                await Task.Yield();
            }

            Assert.That(tutorials.CurrentTutorialId, Is.Null, "the level ended before the transition finished");
            await flow.ExitAsync();
        }

        [Test]
        public void Services_FindPersistentSceneServicesThroughTheSharedProvider()
        {
            var tutorials = new TutorialService(new TransientTutorialProgressStore());
            var application = new MapProvider(typeof(ISharedServiceProvider),
                new SharedProvider(new MapProvider(typeof(ITutorialService), tutorials)));

            var services = new GameplayServices(application);

            Assert.That(services.GetService(typeof(ITutorialService)), Is.SameAs(tutorials),
                "a service of the Persistent scene is not in the application scope");
            Assert.That(services.GetService(typeof(string)), Is.Null);
        }

        [Test]
        public async Task Session_AsksTheGameplaySceneBeforeTheApplication()
        {
            var contextObject = new GameObject("Context");
            try
            {
                GameplaySceneContext context = contextObject.AddComponent<GameplaySceneContext>();
                context.SceneServices = new MapProvider(typeof(string), "scene");
                var mode = new RecordingMode();
                var flow = new GameplayLevelFlow(mode, new Progression(), _resources, null, context,
                    new MapProvider(typeof(string), "application"));

                Assert.That(await flow.StartAsync(First), Is.True);

                Assert.That(mode.Session.Services.GetService(typeof(string)), Is.EqualTo("scene"),
                    "a service both have (the popup service) comes from the gameplay scene");
                await flow.ExitAsync();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(contextObject);
            }
        }

        private class MapProvider : IServiceProvider
        {
            private readonly Type _type;
            private readonly object _service;

            public MapProvider(Type type, object service)
            {
                _type = type;
                _service = service;
            }

            public object GetService(Type serviceType) => serviceType == _type ? _service : null;
        }

        private sealed class SharedProvider : ISharedServiceProvider
        {
            private readonly IServiceProvider _inner;

            public SharedProvider(IServiceProvider inner) => _inner = inner;

            public object GetService(Type serviceType) => _inner.GetService(serviceType);
        }
    }
}
