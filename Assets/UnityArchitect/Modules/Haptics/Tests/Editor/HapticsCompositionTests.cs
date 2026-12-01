using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Haptics.Tests
{
    public sealed class HapticsCompositionTests
    {
        private HapticsConfig _config;
        private IServiceScope _scope;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<HapticsConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                _scope?.Dispose();
            }
            finally
            {
                if (_config != null)
                {
                    UnityEngine.Object.DestroyImmediate(_config);
                }
            }
        }

        [Test]
        public void Config_Defaults_MatchDomainDefaults()
        {
            HapticsOptions options = _config.CreateOptions();
            Assert.That(options.EnabledByDefault, Is.EqualTo(new HapticsOptions().EnabledByDefault));
            Assert.That(options.MinimumIntervalSeconds, Is.EqualTo(HapticsOptions.DefaultMinimumIntervalSeconds));
            Assert.DoesNotThrow(_config.Validate);
        }

        [TestCase(true, 0f)]
        [TestCase(false, HapticsOptions.MaximumIntervalSeconds)]
        public void Config_Values_CreateImmutableSnapshot(bool enabled, float interval)
        {
            SetConfig(enabled, interval);
            HapticsOptions options = _config.CreateOptions();
            SetConfig(!enabled, 0.5f);
            Assert.That(options.EnabledByDefault, Is.EqualTo(enabled));
            Assert.That(options.MinimumIntervalSeconds, Is.EqualTo(interval));
        }

        [TestCase(-1f)]
        [TestCase(11f)]
        public void Config_InvalidInterval_RejectsValidationAndRegistration(float interval)
        {
            SetConfig(true, interval);
            Assert.Throws<ArgumentOutOfRangeException>(_config.Validate);
            var services = new ServiceCollection();
            Assert.Throws<ArgumentOutOfRangeException>(() => services.AddUnityHaptics(_config));
            SetConfig(true, 0.25f);
            Assert.That(services.AddUnityHaptics(_config), Is.SameAs(services));
        }

        [Test]
        public void SceneComposition_UsesRegisteredSnapshotAndSingletons()
        {
            SetConfig(false, 0.25f);
            var services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(new TestDispatcher());
            Assert.That(services.AddUnityHaptics(_config), Is.SameAs(services));
            SetConfig(true, 0.5f);
            _scope = services.BuildScope(new EmptyProvider());

            HapticsOptions options = _scope.GetRequiredService<HapticsOptions>();
            IHapticsService service = _scope.GetRequiredService<IHapticsService>();
            IHapticsProvider provider = _scope.GetRequiredService<IHapticsProvider>();
            Assert.That(_scope.GetRequiredService<HapticsConfig>(), Is.SameAs(_config));
            Assert.That(_scope.GetRequiredService<HapticsOptions>(), Is.SameAs(options));
            Assert.That(_scope.GetRequiredService<IHapticsService>(), Is.SameAs(service));
            Assert.That(_scope.GetRequiredService<IHapticsProvider>(), Is.SameAs(provider));
            Assert.That(service.IsEnabled, Is.False);
            Assert.That(options.MinimumIntervalSeconds, Is.EqualTo(0.25f));
            Assert.That(provider.Capabilities, Is.EqualTo(HapticCapabilities.None));
        }

        [Test]
        public void SceneComposition_UsesDispatcherFromParent()
        {
            var services = new ServiceCollection();
            services.AddUnityHaptics(_config);
            _scope = services.BuildScope(new DispatcherProvider(new TestDispatcher()));
            Assert.That(_scope.GetRequiredService<IHapticsProvider>(), Is.Not.Null);
            Assert.That(_scope.GetRequiredService<IHapticsService>(), Is.Not.Null);
        }

        [Test]
        public void SceneComposition_MissingDispatcher_FailsResolution()
        {
            var services = new ServiceCollection();
            services.AddUnityHaptics(_config);
            _scope = services.BuildScope(new EmptyProvider());
            Assert.Throws<InvalidOperationException>(() => _scope.GetRequiredService<IHapticsProvider>());
            Assert.Throws<InvalidOperationException>(() => _scope.GetRequiredService<IHapticsService>());
        }

        [Test]
        public void SceneComposition_DuplicateRegistration_IsRejected()
        {
            var services = new ServiceCollection();
            services.AddUnityHaptics(_config);
            Assert.Throws<InvalidOperationException>(() => services.AddUnityHaptics(_config));
        }

        [Test]
        public void SceneComposition_NullArguments_AreRejected()
        {
            Assert.That(Assert.Throws<ArgumentNullException>(() => UnityHapticsServiceCollectionExtensions.AddUnityHaptics(null, _config)).ParamName, Is.EqualTo("services"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddUnityHaptics(null)).ParamName, Is.EqualTo("config"));
        }

        [Test]
        public void ModuleComposition_SeparateRegistrations_ResolveSameContracts()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IMainThreadDispatcher>(new TestDispatcher());
            new HapticsModule().ConfigureServices(services);
            new UnityHapticsModule(_config).ConfigureServices(services);
            _scope = services.BuildScope(new EmptyProvider());
            IHapticsService service = _scope.GetRequiredService<IHapticsService>();
            IHapticsProvider provider = _scope.GetRequiredService<IHapticsProvider>();
            Assert.That(service.IsEnabled, Is.True);
            Assert.That(_scope.GetRequiredService<IHapticsService>(), Is.SameAs(service));
            Assert.That(_scope.GetRequiredService<IHapticsProvider>(), Is.SameAs(provider));
        }

        [Test]
        public void ModuleDependencies_AreReadOnlyAndPreserveRequiredTypes()
        {
            var domain = new HapticsModule();
            var platform = new UnityHapticsModule(_config);
            Assert.That(domain.Dependencies, Is.Empty);
            Assert.That(platform.Dependencies, Is.EqualTo(new[] { typeof(HapticsModule), typeof(UnityMainThreadModule) }));
            var dependencies = (IList<Type>)platform.Dependencies;
            Assert.Throws<NotSupportedException>(() => dependencies[0] = typeof(UnityHapticsModule));
            Assert.That(platform.Dependencies[0], Is.EqualTo(typeof(HapticsModule)));
        }

        [Test]
        public void ModuleComposition_MissingDependency_IsRejected()
        {
            var modules = new ModuleCollection();
            modules.Add(new HapticsModule());
            modules.Add(new UnityHapticsModule(_config));
            Assert.Throws<InvalidOperationException>(() => modules.Build(new ServiceCollection()));
        }

        [Test]
        public void ModuleComposition_NullArguments_AreRejected()
        {
            Assert.That(Assert.Throws<ArgumentNullException>(() => new HapticsModule().ConfigureServices(null)).ParamName, Is.EqualTo("services"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsModule(null)).ParamName, Is.EqualTo("config"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsModule(_config).ConfigureServices(null)).ParamName, Is.EqualTo("services"));
        }

        [Test]
        public void Config_DestroyedAsset_IsRejected()
        {
            UnityEngine.Object.DestroyImmediate(_config);
            Assert.Throws<ArgumentNullException>(() => new UnityHapticsModule(_config));
            Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddUnityHaptics(_config));
        }

        private void SetConfig(bool enabled, float interval)
        {
            using (var serialized = new SerializedObject(_config))
            {
                serialized.FindProperty("enabledByDefault").boolValue = enabled;
                serialized.FindProperty("minimumIntervalSeconds").floatValue = interval;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class DispatcherProvider : IServiceProvider
        {
            private readonly IMainThreadDispatcher _dispatcher;

            public DispatcherProvider(IMainThreadDispatcher dispatcher)
            {
                _dispatcher = dispatcher;
            }

            public object GetService(Type serviceType) => serviceType == typeof(IMainThreadDispatcher) ? _dispatcher : null;
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }
    }
}
