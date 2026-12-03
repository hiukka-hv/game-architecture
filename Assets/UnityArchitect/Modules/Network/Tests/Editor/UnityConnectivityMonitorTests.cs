using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Network;
using UnityArchitect.Systems.Threading;
using UnityEngine.TestTools;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class UnityConnectivityMonitorTests
    {
        [Test]
        public void CheckNow_WhenSubscriberThrows_StillCompletesAndNotifiesOthers()
        {
            using var monitor = new UnityConnectivityMonitor(
                new OnlineStatus(), new ReachableProbe(), new SilentLifecycle(), new InlineDispatcher(),
                ConnectivityMonitorOptions.Default);
            int notifications = 0;
            monitor.Changed += snapshot => throw new InvalidOperationException("controlled subscriber");
            monitor.Changed += snapshot => notifications++;
            LogAssert.ignoreFailingMessages = true;

            try
            {
                Task<ConnectivitySnapshot> check = monitor.CheckNowAsync();

                Assert.That(check.Wait(1000), Is.True);
                Assert.That(check.Result.IsOnline, Is.True);
                Assert.That(notifications, Is.GreaterThan(0));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private sealed class OnlineStatus : INetworkStatus
        {
            public NetworkConnectionType ConnectionType => NetworkConnectionType.LocalAreaNetwork;
            public bool HasNetworkInterface => true;
            public event Action<NetworkConnectionType> Changed { add { } remove { } }
        }

        private sealed class ReachableProbe : IConnectivityProbe
        {
            public Task<ConnectivityProbeResult> CheckAsync(CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new ConnectivityProbeResult(ConnectivityProbeStatus.Online, 204L));
            }
        }

        private sealed class InlineDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;

            public bool TryPost(Action action)
            {
                action();
                return true;
            }

            public void Post(Action action) => action();

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(function());
            }
        }

        private sealed class SilentLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }
    }
}
