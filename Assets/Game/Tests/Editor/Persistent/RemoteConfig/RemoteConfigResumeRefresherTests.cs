using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Tests.Persistent.RemoteConfig
{
    public sealed class RemoteConfigResumeRefresherTests
    {
        private DateTime _now;
        private bool _safe;
        private FakeRemoteConfig _remoteConfig;
        private FakeLifecycle _lifecycle;
        private RemoteConfigResumeRefresher _refresher;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);
            _safe = true;
            _remoteConfig = new FakeRemoteConfig();
            _lifecycle = new FakeLifecycle();
            _refresher = new RemoteConfigResumeRefresher(
                _remoteConfig,
                _lifecycle,
                () => _safe,
                new NullLog(),
                () => _now);
            _refresher.InitializeAsync().GetAwaiter().GetResult();
        }

        [TearDown]
        public void TearDown()
        {
            _refresher.ShutdownAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Resume_BeforeInterval_DoesNotRefresh()
        {
            _now = _now.AddHours(RemoteConfigResumeRefresher.RefreshAfterHours - 1);
            _lifecycle.Resume();

            Assert.That(_remoteConfig.RefreshCount, Is.Zero);
            Assert.That(_refresher.IsPending, Is.False);
        }

        [Test]
        public void Resume_AfterInterval_AtSafePoint_RefreshesOnce()
        {
            _now = _now.AddHours(RemoteConfigResumeRefresher.RefreshAfterHours);
            _lifecycle.Resume();
            _lifecycle.Resume();

            Assert.That(_remoteConfig.RefreshCount, Is.EqualTo(1));
            Assert.That(_lifecycle.UpdatedSubscribers, Is.Zero);
        }

        [Test]
        public void Resume_AfterInterval_OutsideSafePoint_WaitsForSafePoint()
        {
            _safe = false;
            _now = _now.AddHours(RemoteConfigResumeRefresher.RefreshAfterHours + 1);
            _lifecycle.Resume();
            _lifecycle.Update();

            Assert.That(_remoteConfig.RefreshCount, Is.Zero);
            Assert.That(_refresher.IsPending, Is.True);

            _safe = true;
            _lifecycle.Update();

            Assert.That(_remoteConfig.RefreshCount, Is.EqualTo(1));
            Assert.That(_refresher.IsPending, Is.False);
            Assert.That(_lifecycle.UpdatedSubscribers, Is.Zero);
        }

        [Test]
        public void Shutdown_ClearsPendingRefreshAndPolling()
        {
            _safe = false;
            _now = _now.AddDays(2);
            _lifecycle.Resume();

            _refresher.ShutdownAsync().GetAwaiter().GetResult();

            Assert.That(_lifecycle.UpdatedSubscribers, Is.Zero);
            Assert.That(_lifecycle.PauseSubscribers, Is.Zero);
        }

        [Test]
        public async Task Shutdown_WhenProviderReenters_WaitsForPublishedRefresh()
        {
            Task shutdown = null;
            TaskCompletionSource<RemoteConfigSnapshot> gate = new TaskCompletionSource<RemoteConfigSnapshot>();
            _remoteConfig.OnRefresh = () =>
            {
                shutdown = _refresher.ShutdownAsync().AsTask();
                return gate.Task;
            };
            _now = _now.AddDays(2);
            _lifecycle.Resume();
            try
            {
                Assert.That(shutdown, Is.Not.Null);
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(_lifecycle.PauseSubscribers, Is.Zero);
                Assert.Throws<InvalidOperationException>(() => _refresher.InitializeAsync());
            }
            finally
            {
                gate.TrySetResult(null);
                if (shutdown != null)
                {
                    await shutdown;
                }
            }

            Assert.That(_remoteConfig.RefreshCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Shutdown_WhenRepeated_DrainsSameInFlightProvider()
        {
            TaskCompletionSource<RemoteConfigSnapshot> gate = new TaskCompletionSource<RemoteConfigSnapshot>();
            _remoteConfig.OnRefresh = () => gate.Task;
            _now = _now.AddDays(2);
            _lifecycle.Resume();
            Task first = _refresher.ShutdownAsync().AsTask();
            Task second = _refresher.ShutdownAsync().AsTask();
            try
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                _lifecycle.Resume();
                Assert.That(_remoteConfig.RefreshCount, Is.EqualTo(1));
            }
            finally
            {
                gate.TrySetResult(null);
                await Task.WhenAll(first, second);
            }
        }

        private sealed class FakeRemoteConfig : IRemoteConfigService
        {
            public int RefreshCount { get; private set; }
            public Func<Task<RemoteConfigSnapshot>> OnRefresh { get; set; }
            public RemoteConfigSnapshot Current => null;
            public bool HasRemoteSource => true;
            public string LastError => string.Empty;

            public event Action<RemoteConfigSnapshot> Changed
            {
                add { }
                remove { }
            }

            public Task<RemoteConfigSnapshot> RefreshAsync(
                CancellationToken cancellationToken = default)
            {
                RefreshCount++;
                return OnRefresh?.Invoke() ?? Task.FromResult<RemoteConfigSnapshot>(null);
            }
        }

        private sealed class FakeLifecycle : IUnityLifecycle
        {
            private Action _updated;
            private Action<bool> _pauseChanged;

            public int UpdatedSubscribers => _updated?.GetInvocationList().Length ?? 0;
            public int PauseSubscribers => _pauseChanged?.GetInvocationList().Length ?? 0;
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;

            public event Action Updated
            {
                add => _updated += value;
                remove => _updated -= value;
            }

            public event Action<bool> PauseChanged
            {
                add => _pauseChanged += value;
                remove => _pauseChanged -= value;
            }

            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public void Resume() => _pauseChanged?.Invoke(false);
            public void Update() => _updated?.Invoke();
        }

        private sealed class NullLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
