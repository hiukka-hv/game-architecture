using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Lifecycle;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class UnityAnalyticsModuleTests
    {
        [Test]
        public void Config_WhenDefault_CreatesMatchingOptions()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();

            try
            {
                Assert.DoesNotThrow(config.Validate);
                AnalyticsOptions options = config.CreateOptions();

                Assert.That(options.CollectionEnabled,
                    Is.EqualTo(config.CollectionEnabled));
                Assert.That(options.QueueCapacity,
                    Is.EqualTo(config.QueueCapacity));
                Assert.That(options.BatchSize,
                    Is.EqualTo(config.BatchSize));
                Assert.That(options.MaximumPropertiesPerEvent,
                    Is.EqualTo(config.MaximumPropertiesPerEvent));
                Assert.That(options.MaximumStringLength,
                    Is.EqualTo(config.MaximumStringLength));
                Assert.That(config.AnalyticsEventChannel, Is.Null);
                Assert.That(config.UserProperties, Is.Empty);
                Assert.That(config.RetiredUserPropertyNames, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Config_WhenRetiredNameDuplicatesActiveName_RejectsConfig()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            var variable = ScriptableObject.CreateInstance<
                UnityArchitect.Platforms.Unity.Events.IntVariable>();

            try
            {
                var serialized = new SerializedObject(config);
                SerializedProperty active =
                    serialized.FindProperty("userProperties");
                active.arraySize = 1;
                SerializedProperty binding =
                    active.GetArrayElementAtIndex(0);
                binding.FindPropertyRelative("propertyName").stringValue =
                    "player_level";
                binding.FindPropertyRelative("source").objectReferenceValue =
                    variable;

                SerializedProperty retired =
                    serialized.FindProperty("retiredUserPropertyNames");
                retired.arraySize = 1;
                retired.GetArrayElementAtIndex(0).stringValue =
                    "player_level";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.Throws<InvalidOperationException>(config.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(variable);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Module_WhenConfigured_RegistersOneSharedService()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            TestProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    TestProviderFactoryAsset>();
            var provider = new RecordingAnalyticsProvider();
            var lifecycle = new TestUnityLifecycle();
            factory.Provider = provider;

            try
            {
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IUnityLifecycle>(lifecycle);
                var module = new UnityAnalyticsModule(config, factory);

                Assert.That(
                    module.Dependencies,
                    Does.Contain(typeof(AnalyticsModule)));
                Assert.That(
                    module.Dependencies,
                    Does.Contain(typeof(UnityLifecycleModule)));
                module.ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    IAnalyticsService first = application.Services
                        .GetRequiredService<IAnalyticsService>();
                    IAnalyticsService second = application.Services
                        .GetRequiredService<IAnalyticsService>();

                    Assert.That(first, Is.SameAs(second));
                    Assert.That(first.Current.State,
                        Is.EqualTo(AnalyticsServiceState.Uninitialized));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Module_WhenDomainConfiguredFirst_RegistersOneSharedService()
        {
            var config = ScriptableObject.CreateInstance<AnalyticsConfig>();
            var factory = ScriptableObject.CreateInstance<TestProviderFactoryAsset>();
            factory.Provider = new RecordingAnalyticsProvider();

            try
            {
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IUnityLifecycle>(new TestUnityLifecycle());
                new AnalyticsModule().ConfigureServices(builder.Services);
                new UnityAnalyticsModule(config, factory).ConfigureServices(builder.Services);
                using IApplication application = builder.Build();
                Assert.That(application.Services.GetRequiredService<IAnalyticsService>(), Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Config_RetiredNameExceedsLimit_RejectsBeforeComposition()
        {
            var config = ScriptableObject.CreateInstance<AnalyticsConfig>();
            try
            {
                var serialized = new SerializedObject(config);
                serialized.FindProperty("maximumStringLength").intValue = 4;
                SerializedProperty retired = serialized.FindProperty("retiredUserPropertyNames");
                retired.arraySize = 1;
                retired.GetArrayElementAtIndex(0).stringValue = "level";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.Throws<InvalidOperationException>(config.Validate);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Module_WhenRequiredInputMissing_RejectsComposition()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            TestProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    TestProviderFactoryAsset>();

            try
            {
                Assert.Throws<ArgumentNullException>(
                    () => new UnityAnalyticsModule(null, factory));
                Assert.Throws<ArgumentNullException>(
                    () => new UnityAnalyticsModule(config, null));

                var module = new UnityAnalyticsModule(config, factory);
                Assert.Throws<ArgumentNullException>(
                    () => module.ConfigureServices(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Module_WhenFactoryReturnsNull_FailsOnFirstResolution()
        {
            AnalyticsConfig config =
                ScriptableObject.CreateInstance<AnalyticsConfig>();
            TestProviderFactoryAsset factory =
                ScriptableObject.CreateInstance<
                    TestProviderFactoryAsset>();

            try
            {
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IUnityLifecycle>(
                    new TestUnityLifecycle());
                new UnityAnalyticsModule(config, factory)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    Assert.Throws<InvalidOperationException>(
                        () => application.Services
                            .GetRequiredService<IAnalyticsService>());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void LifecycleFlushTrigger_WhenStateChanges_FiresOncePerBoundary()
        {
            var lifecycle = new TestUnityLifecycle();
            using var trigger =
                new UnityAnalyticsLifecycleFlushTrigger(lifecycle);
            int requests = 0;
            trigger.FlushRequested += () =>
                throw new InvalidOperationException("observer failure");
            trigger.FlushRequested += () => requests++;

            lifecycle.SetPaused(true);
            lifecycle.SetPaused(true);
            lifecycle.SetFocus(false);
            lifecycle.RaiseLowMemory();
            lifecycle.RaiseQuitting();

            Assert.That(requests, Is.EqualTo(3));

            trigger.Dispose();
            lifecycle.RaiseLowMemory();
            Assert.That(requests, Is.EqualTo(3));
        }

        [Test]
        public void LifecycleFlushTrigger_WithInterval_FiresWhenItElapsesWhileInForeground()
        {
            var lifecycle = new TestUnityLifecycle();
            double now = 0d;
            using var trigger = new UnityAnalyticsLifecycleFlushTrigger(lifecycle, 10f, () => now);
            int requests = 0;
            trigger.FlushRequested += () => requests++;

            now = 9d;
            lifecycle.RaiseUnusedEvents();
            now = 10d;
            lifecycle.RaiseUnusedEvents();
            lifecycle.RaiseUnusedEvents();
            Assert.That(requests, Is.EqualTo(1));

            now = 30d;
            lifecycle.SetPaused(true);
            lifecycle.RaiseUnusedEvents();
            Assert.That(requests, Is.EqualTo(2), "Backgrounding requests once; the timer waits for the foreground.");
        }

        [TestCase(1)]
        [TestCase(8)]
        public async Task LifecyclePause_EventTrackedByALaterSubscriber_ReachesTheProviderBeforeTheCallbackReturns(
            int batchSize)
        {
            var lifecycle = new TestUnityLifecycle();
            var provider = new RecordingAnalyticsProvider();
            using var trigger = new UnityAnalyticsLifecycleFlushTrigger(lifecycle);
            using var service = new AnalyticsService(provider, new AnalyticsOptions(batchSize: batchSize), trigger);
            await service.InitializeAsync();
            lifecycle.PauseChanged += paused => service.Track("level_exit");

            lifecycle.SetPaused(true);

            Assert.That(provider.SentEvents, Has.Count.EqualTo(1),
                "The app may be closed before another frame runs, so the event cannot wait for one.");
        }

        [Test]
        public async Task LifecyclePause_EventTrackedJustBefore_ReachesTheProviderBeforeTheCallbackReturns()
        {
            var lifecycle = new TestUnityLifecycle();
            var provider = new RecordingAnalyticsProvider();
            using var trigger = new UnityAnalyticsLifecycleFlushTrigger(lifecycle);
            using var service = new AnalyticsService(provider, new AnalyticsOptions(batchSize: 1), trigger);
            await service.InitializeAsync();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new NeverRunningContext());
            try
            {
                service.Track("level_end");
                Assert.That(provider.SentEvents, Is.Empty);

                lifecycle.SetPaused(true);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            Assert.That(provider.SentEvents, Has.Count.EqualTo(1));
        }

        private sealed class NeverRunningContext : SynchronizationContext
        {
            public override void Post(SendOrPostCallback callback, object state)
            {
            }
        }

        private sealed class TestProviderFactoryAsset :
            UnityAnalyticsProviderFactoryAsset
        {
            public IAnalyticsProvider Provider { get; set; }

            public override IAnalyticsProvider CreateProvider(
                IServiceProvider services)
            {
                return Provider;
            }
        }

        private sealed class TestUnityLifecycle : IUnityLifecycle
        {
            public bool HasFocus { get; private set; } = true;
            public bool IsPaused { get; private set; }
            public bool IsQuitting { get; private set; }

            public event Action Updated;
            public event Action LateUpdated;
            public event Action FixedUpdated;
            public event Action<bool> FocusChanged;
            public event Action<bool> PauseChanged;
            public event Action LowMemory;
            public event Action Quitting;

            public void SetFocus(bool hasFocus)
            {
                HasFocus = hasFocus;
                FocusChanged?.Invoke(hasFocus);
            }

            public void SetPaused(bool paused)
            {
                IsPaused = paused;
                PauseChanged?.Invoke(paused);
            }

            public void RaiseLowMemory()
            {
                LowMemory?.Invoke();
            }

            public void RaiseQuitting()
            {
                IsQuitting = true;
                Quitting?.Invoke();
            }

            public void RaiseUnusedEvents()
            {
                Updated?.Invoke();
                LateUpdated?.Invoke();
                FixedUpdated?.Invoke();
            }
        }
    }
}
