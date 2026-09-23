using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowCompositionTests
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
        public void Context_WhenProviderIsNull_RejectsConstruction()
        {
            Assert.Throws<ArgumentNullException>(
                () => new GameFlowContext(null));
        }

        [Test]
        public void GetRequiredService_WhenResolving_UsesApplicationScopeOnly()
        {
            TestService sharedService =
                new TestService("shared");
            TestService localService =
                new TestService("local");
            TestSharedServiceProvider sharedProvider =
                new TestSharedServiceProvider(sharedService);
            TestServiceProvider provider =
                new TestServiceProvider(
                    sharedProvider,
                    localService);
            GameFlowContext context =
                new GameFlowContext(provider);

            Assert.That(
                context.GetRequiredService<TestService>(),
                Is.SameAs(localService));

            provider.LocalService = null;

            Assert.Throws<InvalidOperationException>(
                () => context.GetRequiredService<TestService>());
        }

        [Test]
        public void GetRequiredSharedService_WhenResolving_UsesSharedScopeOnly()
        {
            TestService sharedService =
                new TestService("shared");
            TestService localService =
                new TestService("local");
            TestSharedServiceProvider sharedProvider =
                new TestSharedServiceProvider(sharedService);
            TestServiceProvider provider =
                new TestServiceProvider(
                    sharedProvider,
                    localService);
            GameFlowContext context =
                new GameFlowContext(
                    provider,
                    sharedProvider);

            Assert.That(
                context.GetRequiredSharedService<TestService>(),
                Is.SameAs(sharedService));

            sharedProvider.Service = null;

            Assert.Throws<InvalidOperationException>(
                () => context.GetRequiredSharedService<TestService>());
        }

        [Test]
        public void GetRequiredSharedService_WhenScopeIsNotSupplied_RejectsResolution()
        {
            TestSharedServiceProvider sharedProvider =
                new TestSharedServiceProvider(
                    new TestService("shared"));
            TestServiceProvider provider =
                new TestServiceProvider(
                    sharedProvider,
                    new TestService("local"));
            GameFlowContext context =
                new GameFlowContext(provider);

            InvalidOperationException failure =
                Assert.Throws<InvalidOperationException>(
                    () => context.GetRequiredSharedService<TestService>());

            Assert.That(failure.Message, Does.Contain("shared service scope"));
        }

        [Test]
        public void Module_WhenConfigured_RegistersStableContracts()
        {
            GameFlowModule module = new GameFlowModule();

            Assert.That(module.Dependencies, Is.Empty);
            Assert.Throws<ArgumentNullException>(
                () => module.ConfigureServices(null));

            GameFlowPipelineConfig pipeline =
                CreatePipeline();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            module.ConfigureServices(builder.Services);

            using (IApplication application = builder.Build())
            {
                IGameFlow firstFlow = application.Services
                    .GetRequiredService<IGameFlow>();
                IGameFlow secondFlow = application.Services
                    .GetRequiredService<IGameFlow>();
                IGameFlowProgress firstProgress = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                IGameFlowProgress secondProgress = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                IGameFlowDiagnostics firstDiagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>();
                IGameFlowDiagnostics secondDiagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>();

                Assert.That(secondFlow, Is.SameAs(firstFlow));
                Assert.That(secondProgress, Is.SameAs(firstProgress));
                Assert.That(secondDiagnostics, Is.SameAs(firstDiagnostics));
                IReadOnlyList<IGameFlowFailureHandler> failureHandlers =
                    application.Services
                        .GetServices<IGameFlowFailureHandler>();
                IReadOnlyList<IApplicationCompositionValidator> validators =
                    application.Services
                        .GetServices<IApplicationCompositionValidator>();

                Assert.That(failureHandlers.Count, Is.EqualTo(1));
                Assert.That(validators.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void Installer_WhenConfigured_ValidatesBeforeRegisteringComposition()
        {
            GameObject host = new GameObject("GameFlowInstallerHost");
            _createdObjects.Add(host);
            UnityGameFlowInstaller installer =
                host.AddComponent<UnityGameFlowInstaller>();
            UnityApplicationContext context =
                new UnityApplicationContext(
                    host,
                    host.transform,
                    true);
            ApplicationBuilder builder = new ApplicationBuilder();

            Assert.That(
                host.GetComponents<GameFlowRunner>(),
                Has.Length.EqualTo(1));
            Assert.Throws<InvalidOperationException>(
                () => installer.Install(builder, context));

            GameFlowPipelineConfig pipeline =
                CreatePipeline();
            SetField(installer, "pipelineConfig", pipeline);

            Assert.Throws<ArgumentNullException>(
                () => installer.Install(null, context));
            Assert.Throws<ArgumentNullException>(
                () => installer.Install(builder, null));
            Assert.DoesNotThrow(
                () => installer.Install(builder, context));

            using (IApplication application = builder.Build())
            {
                Assert.That(
                    application.Services
                        .GetRequiredService<GameFlowPipelineConfig>(),
                    Is.SameAs(pipeline));
                Assert.That(
                    application.Services.GetRequiredService<IGameFlow>(),
                    Is.Not.Null);
            }
        }

        private GameFlowPipelineConfig CreatePipeline()
        {
            NoOpStep step = CreateAsset<NoOpStep>();
            step.name = "NoOp";
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(
                phase,
                "executionMode",
                GameFlowExecutionMode.Sequential);
            SetField(phase, "steps", new GameFlowStep[] { step });

            GameFlowPipelineConfig pipeline =
                CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });
            return pipeline;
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

        private sealed class NoOpStep : GameFlowStep
        {
            public override UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return UniTask.CompletedTask;
            }
        }

        private sealed class TestService
        {
            public string Name { get; }

            public TestService(
                string name)
            {
                Name = name;
            }
        }

        private sealed class TestSharedServiceProvider : ISharedServiceProvider
        {
            public TestService Service { get; set; }

            public TestSharedServiceProvider(
                TestService service)
            {
                Service = service;
            }

            public object GetService(
                Type serviceType)
            {
                return serviceType == typeof(TestService)
                    ? Service
                    : null;
            }
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly ISharedServiceProvider _sharedProvider;

            public TestService LocalService { get; set; }

            public TestServiceProvider(
                ISharedServiceProvider sharedProvider,
                TestService localService)
            {
                _sharedProvider = sharedProvider;
                LocalService = localService;
            }

            public object GetService(
                Type serviceType)
            {
                if (serviceType == typeof(ISharedServiceProvider))
                {
                    return _sharedProvider;
                }

                return serviceType == typeof(TestService)
                    ? LocalService
                    : null;
            }
        }
    }
}
