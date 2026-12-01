using System;
using System.Threading;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics.Tests
{
    public sealed class HapticsDomainTests
    {
        private TestProvider _provider;
        private IServiceScope _scope;
        private IHapticsService _service;

        [SetUp]
        public void SetUp()
        {
            _provider = new TestProvider();
        }

        [TearDown]
        public void TearDown()
        {
            _scope?.Dispose();
        }

        [Test]
        public void Options_Defaults_ArePreserved()
        {
            var options = new HapticsOptions();
            Assert.That(options.EnabledByDefault, Is.True);
            Assert.That(options.MinimumIntervalSeconds, Is.EqualTo(0.05f));
            Assert.That(HapticsOptions.MaximumIntervalSeconds, Is.EqualTo(10f));
        }

        [TestCase(0f)]
        [TestCase(0.25f)]
        [TestCase(HapticsOptions.MaximumIntervalSeconds)]
        public void Options_ValidInterval_IsPreserved(float interval)
        {
            var options = new HapticsOptions(false, interval);
            Assert.That(options.EnabledByDefault, Is.False);
            Assert.That(options.MinimumIntervalSeconds, Is.EqualTo(interval));
        }

        [TestCase(-0.01f)]
        [TestCase(10.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Options_InvalidInterval_ThrowsWithParameter(float interval)
        {
            ArgumentOutOfRangeException failure = Assert.Throws<ArgumentOutOfRangeException>(() => new HapticsOptions(true, interval));
            Assert.That(failure.ParamName, Is.EqualTo("minimumIntervalSeconds"));
            Assert.That(failure.ActualValue, Is.EqualTo(interval));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Service_InitialEnableState_FollowsOptions(bool enabled)
        {
            CreateService(enabled);
            Assert.That(_service.IsEnabled, Is.EqualTo(enabled));
            Assert.That(_provider.CapabilityReads, Is.Zero);
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [Test]
        public void Service_EnableChanges_DoNotCallProvider()
        {
            CreateService(true);
            _service.SetEnabled(false);
            Assert.That(_service.IsEnabled, Is.False);
            _service.SetEnabled(false);
            _service.SetEnabled(true);
            Assert.That(_service.IsEnabled, Is.True);
            Assert.That(_provider.CapabilityReads, Is.Zero);
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [TestCase(HapticPattern.Selection, 0)]
        [TestCase(HapticPattern.Light, 1)]
        [TestCase(HapticPattern.Medium, 2)]
        [TestCase(HapticPattern.Heavy, 3)]
        [TestCase(HapticPattern.Success, 4)]
        [TestCase(HapticPattern.Warning, 5)]
        [TestCase(HapticPattern.Error, 6)]
        public void Play_ValidPattern_ForwardsUnchanged(HapticPattern pattern, int value)
        {
            CreateService(true);
            Assert.That((int)pattern, Is.EqualTo(value));
            Assert.That(_service.TryPlay(pattern), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_provider.LastPattern, Is.EqualTo(pattern));
            Assert.That(_provider.CapabilityReads, Is.EqualTo(1));
            Assert.That(_provider.PlayCalls, Is.EqualTo(1));
        }

        [TestCase(false, -1)]
        [TestCase(true, -1)]
        [TestCase(false, 7)]
        [TestCase(true, 7)]
        public void Play_InvalidPattern_PrecedesEnableAndCapabilityChecks(bool enabled, int value)
        {
            CreateService(enabled);
            HapticPattern pattern = (HapticPattern)value;
            ArgumentOutOfRangeException failure = Assert.Throws<ArgumentOutOfRangeException>(() => _service.TryPlay(pattern));
            Assert.That(failure.ParamName, Is.EqualTo("pattern"));
            Assert.That(failure.ActualValue, Is.EqualTo(pattern));
            Assert.That(_provider.CapabilityReads, Is.Zero);
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [TestCase(HapticCapabilities.None)]
        [TestCase(HapticCapabilities.Basic)]
        [TestCase(HapticCapabilities.SemanticPatterns)]
        public void Play_Disabled_DoesNotConsultProvider(HapticCapabilities capabilities)
        {
            CreateService(false);
            _provider.CurrentCapabilities = capabilities;
            Assert.That(_service.TryPlay(HapticPattern.Selection), Is.EqualTo(HapticPlayResult.Disabled));
            Assert.That(_provider.CapabilityReads, Is.Zero);
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [Test]
        public void Play_Unsupported_DoesNotCallPlay()
        {
            CreateService(true);
            _provider.CurrentCapabilities = HapticCapabilities.None;
            Assert.That(_service.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Unsupported));
            Assert.That(_provider.CapabilityReads, Is.EqualTo(1));
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [TestCase(HapticCapabilities.None)]
        [TestCase(HapticCapabilities.Basic)]
        [TestCase(HapticCapabilities.SemanticPatterns)]
        [TestCase(HapticCapabilities.Basic | HapticCapabilities.SemanticPatterns)]
        public void Capabilities_ReflectProviderEvenWhenDisabled(HapticCapabilities capabilities)
        {
            CreateService(false);
            _provider.CurrentCapabilities = capabilities;
            Assert.That(_service.Capabilities, Is.EqualTo(capabilities));
            Assert.That(_provider.CapabilityReads, Is.EqualTo(1));
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [TestCase(HapticPlayResult.Played, 0)]
        [TestCase(HapticPlayResult.Disabled, 1)]
        [TestCase(HapticPlayResult.Unsupported, 2)]
        [TestCase(HapticPlayResult.RateLimited, 3)]
        [TestCase(HapticPlayResult.WrongThread, 4)]
        [TestCase(HapticPlayResult.Failed, 5)]
        public void Play_ProviderResult_IsForwarded(HapticPlayResult result, int value)
        {
            CreateService(true);
            _provider.Result = result;
            Assert.That((int)result, Is.EqualTo(value));
            Assert.That(_service.TryPlay(HapticPattern.Success), Is.EqualTo(result));
            Assert.That(_provider.PlayCalls, Is.EqualTo(1));
        }

        [Test]
        public void Play_SemanticCapability_ForwardsPattern()
        {
            CreateService(true);
            _provider.CurrentCapabilities = HapticCapabilities.SemanticPatterns;
            Assert.That(_service.TryPlay(HapticPattern.Warning), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_provider.LastPattern, Is.EqualTo(HapticPattern.Warning));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Play_ProviderException_IsNotSwallowed(bool capabilityFailure)
        {
            CreateService(true);
            var expected = new InvalidOperationException("Injected provider failure.");
            if (capabilityFailure)
            {
                _provider.CapabilityFailure = expected;
            }
            else
            {
                _provider.PlayFailure = expected;
            }

            Assert.That(Assert.Throws<InvalidOperationException>(() => _service.TryPlay(HapticPattern.Light)), Is.SameAs(expected));
            Assert.That(_provider.PlayCalls, Is.EqualTo(capabilityFailure ? 0 : 1));
        }

        [Test]
        public void Enable_WorkerWrite_IsVisibleToCaller()
        {
            CreateService(true);
            Thread worker = new Thread(() => _service.SetEnabled(false));
            worker.Start();
            worker.Join();
            Assert.That(_service.IsEnabled, Is.False);
            Assert.That(_service.TryPlay(HapticPattern.Selection), Is.EqualTo(HapticPlayResult.Disabled));
            Assert.That(_provider.PlayCalls, Is.Zero);
        }

        [Test]
        public void Enable_CallerWrite_IsVisibleToWorker()
        {
            CreateService(false);
            bool observed = false;
            _service.SetEnabled(true);
            Thread worker = new Thread(() => observed = _service.IsEnabled);
            worker.Start();
            worker.Join();
            Assert.That(observed, Is.True);
        }

        private void CreateService(bool enabled)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IHapticsProvider>(_provider);
            services.AddSingleton(new HapticsOptions(enabled));
            new HapticsModule().ConfigureServices(services);
            _scope = services.BuildScope(new EmptyProvider());
            _service = _scope.GetRequiredService<IHapticsService>();
        }

        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class TestProvider : IHapticsProvider
        {
            public HapticCapabilities CurrentCapabilities { get; set; } = HapticCapabilities.Basic;
            public HapticPlayResult Result { get; set; } = HapticPlayResult.Played;
            public Exception CapabilityFailure { get; set; }
            public Exception PlayFailure { get; set; }
            public int CapabilityReads { get; private set; }
            public int PlayCalls { get; private set; }
            public HapticPattern LastPattern { get; private set; }

            public HapticCapabilities Capabilities
            {
                get
                {
                    CapabilityReads++;
                    if (CapabilityFailure != null)
                    {
                        throw CapabilityFailure;
                    }

                    return CurrentCapabilities;
                }
            }

            public HapticPlayResult TryPlay(HapticPattern pattern)
            {
                PlayCalls++;
                LastPattern = pattern;
                if (PlayFailure != null)
                {
                    throw PlayFailure;
                }

                return Result;
            }
        }
    }
}
