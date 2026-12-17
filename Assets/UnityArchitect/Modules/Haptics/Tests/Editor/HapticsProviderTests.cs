using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Haptics.Tests
{
    public sealed class HapticsProviderTests
    {
        private TestDispatcher _dispatcher;
        private TestDevice _device;

        [SetUp]
        public void SetUp()
        {
            _dispatcher = new TestDispatcher();
            _device = new TestDevice();
        }

        [TestCase(true, HapticCapabilities.Basic | HapticCapabilities.SemanticPatterns)]
        [TestCase(false, HapticCapabilities.None)]
        public void Capabilities_AreProbedOnceAtInitialization(bool supported, HapticCapabilities expected)
        {
            _device.Supported = supported;
            UnityHapticsProvider provider = CreateProvider();
            _device.Supported = !supported;
            _dispatcher.IsMainThread = false;
            Assert.That(provider.Capabilities, Is.EqualTo(expected));
            Assert.That(provider.Capabilities, Is.EqualTo(expected));
            Assert.That(_device.ProbeCalls, Is.EqualTo(1));
            Assert.That(_device.ClockCalls, Is.Zero);
            Assert.That(_device.VibrationCalls, Is.Zero);
        }

        [Test]
        public void Initialization_RejectsWrongThreadBeforeDeviceProbe()
        {
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => CreateProvider());
            Assert.That(_device.ProbeCalls, Is.Zero);
            Assert.That(_device.ClockCalls, Is.Zero);
            Assert.That(_device.VibrationCalls, Is.Zero);
        }

        [Test]
        public void Initialization_RejectsNullDependencies()
        {
            var options = new HapticsOptions();
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(null, options, Pulses())).ParamName, Is.EqualTo("mainThread"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(_dispatcher, null, Pulses())).ParamName, Is.EqualTo("options"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(_dispatcher, options, null, _device.ReadTime, _device.Vibrate)).ParamName, Is.EqualTo("supportsVibration"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(_dispatcher, options, _device.Probe, null, _device.Vibrate)).ParamName, Is.EqualTo("readTime"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(_dispatcher, options, _device.Probe, _device.ReadTime, null)).ParamName, Is.EqualTo("vibrate"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new UnityHapticsProvider(_dispatcher, options, null)).ParamName, Is.EqualTo("pulses"));
            Assert.That(Assert.Throws<ArgumentException>(() => new UnityHapticsProvider(_dispatcher, options, new HapticPulse[1])).ParamName, Is.EqualTo("pulses"));
            Assert.That(_device.ProbeCalls, Is.Zero);
        }

        [Test]
        public void Initialization_ProbeFailure_IsPreserved()
        {
            var expected = new InvalidOperationException("Injected capability failure.");
            _device.ProbeFailure = expected;
            Assert.That(Assert.Throws<InvalidOperationException>(() => CreateProvider()), Is.SameAs(expected));
            Assert.That(_device.VibrationCalls, Is.Zero);
        }

        [Test]
        public void ProductionProvider_Editor_IsUnsupportedWithoutDeviceRequest()
        {
            var provider = new UnityHapticsProvider(_dispatcher, new HapticsOptions(), Pulses());
            Assert.That(provider.Capabilities, Is.EqualTo(HapticCapabilities.None));
            Assert.That(provider.TryPlay(HapticPattern.Selection), Is.EqualTo(HapticPlayResult.Unsupported));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Play_Unsupported_PrecedesThreadGuard(bool isMainThread)
        {
            _device.Supported = false;
            UnityHapticsProvider provider = CreateProvider();
            _dispatcher.IsMainThread = isMainThread;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Unsupported));
            Assert.That(_device.ClockCalls, Is.Zero);
            Assert.That(_device.VibrationCalls, Is.Zero);
        }

        [TestCase(-1, true)]
        [TestCase(7, true)]
        [TestCase(-1, false)]
        [TestCase(7, false)]
        public void Play_InvalidPattern_PrecedesCapabilityAndThreadGuards(int value, bool supported)
        {
            _device.Supported = supported;
            UnityHapticsProvider provider = CreateProvider();
            _dispatcher.IsMainThread = false;
            HapticPattern pattern = (HapticPattern)value;
            ArgumentOutOfRangeException failure = Assert.Throws<ArgumentOutOfRangeException>(() => provider.TryPlay(pattern));
            Assert.That(failure.ParamName, Is.EqualTo("pattern"));
            Assert.That(failure.ActualValue, Is.EqualTo(pattern));
            Assert.That(_device.ClockCalls, Is.Zero);
            Assert.That(_device.VibrationCalls, Is.Zero);
        }

        [TestCase(HapticPattern.Selection)]
        [TestCase(HapticPattern.Light)]
        [TestCase(HapticPattern.Medium)]
        [TestCase(HapticPattern.Heavy)]
        [TestCase(HapticPattern.Success)]
        [TestCase(HapticPattern.Warning)]
        [TestCase(HapticPattern.Error)]
        public void Play_EveryPattern_ReachesTheDeviceAsItself(HapticPattern pattern)
        {
            UnityHapticsProvider provider = CreateProvider();
            Assert.That(provider.TryPlay(pattern), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_device.ClockCalls, Is.EqualTo(1));
            Assert.That(_device.VibrationCalls, Is.EqualTo(1));
            Assert.That(_device.LastPattern, Is.EqualTo(pattern));
            Assert.That(provider.Capabilities & HapticCapabilities.SemanticPatterns, Is.Not.EqualTo(HapticCapabilities.None));
        }

        [Test]
        public void Play_WrongThread_DoesNotReadClockOrConsumeCooldown()
        {
            UnityHapticsProvider provider = CreateProvider();
            _dispatcher.IsMainThread = false;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.WrongThread));
            Assert.That(_device.ClockCalls, Is.Zero);
            Assert.That(_device.VibrationCalls, Is.Zero);
            _dispatcher.IsMainThread = true;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
        }

        [Test]
        public void Play_Cooldown_UsesExactBoundaryAndIsSharedAcrossPatterns()
        {
            UnityHapticsProvider provider = CreateProvider(0.25f);
            _device.Now = 10d;
            Assert.That(provider.TryPlay(HapticPattern.Selection), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(provider.TryPlay(HapticPattern.Heavy), Is.EqualTo(HapticPlayResult.RateLimited));
            _device.Now = 10.249d;
            Assert.That(provider.TryPlay(HapticPattern.Warning), Is.EqualTo(HapticPlayResult.RateLimited));
            _device.Now = 10.25d;
            Assert.That(provider.TryPlay(HapticPattern.Success), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(provider.TryPlay(HapticPattern.Error), Is.EqualTo(HapticPlayResult.RateLimited));
            Assert.That(_device.VibrationCalls, Is.EqualTo(2));
        }

        [Test]
        public void Play_ZeroInterval_AllowsRequestsAtSameTime()
        {
            UnityHapticsProvider provider = CreateProvider(0f);
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_device.VibrationCalls, Is.EqualTo(2));
        }

        [Test]
        public void Play_MaximumInterval_UsesConfiguredDuration()
        {
            UnityHapticsProvider provider = CreateProvider(HapticsOptions.MaximumIntervalSeconds);
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            _device.Now = HapticsOptions.MaximumIntervalSeconds - 0.001d;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.RateLimited));
            _device.Now = HapticsOptions.MaximumIntervalSeconds;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_device.VibrationCalls, Is.EqualTo(2));
        }

        [Test]
        public void Play_Failure_DoesNotAdvanceCooldown()
        {
            UnityHapticsProvider provider = CreateProvider(0.25f);
            _device.VibrationFailure = new InvalidOperationException("Injected vibration failure.");
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Failed));
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Failed));
            _device.VibrationFailure = null;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.RateLimited));
            Assert.That(_device.VibrationCalls, Is.EqualTo(3));
        }

        [Test]
        public void Play_FailureAfterCooldown_AllowsImmediateRetry()
        {
            UnityHapticsProvider provider = CreateProvider(0.25f);
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            _device.Now = 0.25d;
            _device.VibrationFailure = new InvalidOperationException("Injected vibration failure.");
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Failed));
            _device.VibrationFailure = null;
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(provider.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.RateLimited));
        }

        [Test]
        public void Play_Cooldown_IsOwnedByProviderInstance()
        {
            UnityHapticsProvider first = CreateProvider();
            UnityHapticsProvider second = CreateProvider();
            Assert.That(first.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(first.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.RateLimited));
            Assert.That(second.TryPlay(HapticPattern.Light), Is.EqualTo(HapticPlayResult.Played));
            Assert.That(_device.VibrationCalls, Is.EqualTo(2));
        }

        private static HapticPulse[] Pulses()
        {
            var config = UnityEngine.ScriptableObject.CreateInstance<HapticsConfig>();
            try
            {
                return config.CreatePulses();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private UnityHapticsProvider CreateProvider(float interval = 0.25f)
        {
            return new UnityHapticsProvider(_dispatcher, new HapticsOptions(true, interval), _device.Probe, _device.ReadTime, _device.Vibrate);
        }

        private sealed class TestDevice
        {
            public bool Supported { get; set; } = true;
            public double Now { get; set; }
            public Exception ProbeFailure { get; set; }
            public Exception VibrationFailure { get; set; }
            public int ProbeCalls { get; private set; }
            public int ClockCalls { get; private set; }
            public int VibrationCalls { get; private set; }
            public HapticPattern LastPattern { get; private set; }

            public bool Probe()
            {
                ProbeCalls++;
                if (ProbeFailure != null)
                {
                    throw ProbeFailure;
                }

                return Supported;
            }

            public double ReadTime()
            {
                ClockCalls++;
                return Now;
            }

            public void Vibrate(HapticPattern pattern)
            {
                VibrationCalls++;
                LastPattern = pattern;
                if (VibrationFailure != null)
                {
                    throw VibrationFailure;
                }
            }
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }
    }
}
