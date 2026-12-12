using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Network;

namespace Game.Tests.Persistent.Network
{
    public sealed class ConnectivityGateTests
    {
        [TestCase(
            ConnectivityAccessPolicy.AccessMode.OfflineCapable,
            IConnectivityGate.AccessDecision.Allowed)]
        [TestCase(
            ConnectivityAccessPolicy.AccessMode.OnlinePreferred,
            IConnectivityGate.AccessDecision.Degraded)]
        [TestCase(
            ConnectivityAccessPolicy.AccessMode.OnlineRequired,
            IConnectivityGate.AccessDecision.Blocked)]
        public void Evaluate_WhenProbeIsOffline_AppliesAccessPolicy(
            ConnectivityAccessPolicy.AccessMode mode,
            IConnectivityGate.AccessDecision expected)
        {
            MutableNetworkStatus status = new MutableNetworkStatus(
                NetworkConnectionType.LocalAreaNetwork);
            MutableConnectivityMonitor monitor =
                new MutableConnectivityMonitor(
                    new ConnectivitySnapshot(
                        ConnectivityState.ServiceUnavailable,
                        NetworkConnectionType.LocalAreaNetwork,
                        503));
            ConnectivityAccessPolicy policy = CreatePolicy(
                mode,
                ConnectivityAccessPolicy.ValidationMode.ActiveProbe);

            try
            {
                using (ConnectivityGate gate =
                    new ConnectivityGate(status, monitor))
                {
                    IConnectivityGate.AccessResult result = gate.Evaluate(
                        policy,
                        monitor.Current);
                    Assert.That(result.Decision, Is.EqualTo(expected));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public async Task EvaluateAsync_WhenActiveProbeConfigured_UsesFreshResult()
        {
            MutableNetworkStatus status = new MutableNetworkStatus(
                NetworkConnectionType.LocalAreaNetwork);
            MutableConnectivityMonitor monitor =
                new MutableConnectivityMonitor(
                    new ConnectivitySnapshot(
                        ConnectivityState.Online,
                        NetworkConnectionType.LocalAreaNetwork,
                        204));
            ConnectivityAccessPolicy policy = CreatePolicy(
                ConnectivityAccessPolicy.AccessMode.OnlineRequired,
                ConnectivityAccessPolicy.ValidationMode.ActiveProbe);

            try
            {
                using (ConnectivityGate gate =
                    new ConnectivityGate(status, monitor))
                {
                    IConnectivityGate.AccessResult result = await gate
                        .EvaluateAsync(policy);
                    Assert.That(result.IsAllowed, Is.True);
                    Assert.That(monitor.CheckCount, Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public async Task EvaluateAsync_WhenActiveProbeMissing_PublishesDegradedState()
        {
            MutableNetworkStatus status = new MutableNetworkStatus(
                NetworkConnectionType.LocalAreaNetwork);
            ConnectivityAccessPolicy policy = CreatePolicy(
                ConnectivityAccessPolicy.AccessMode.OnlinePreferred,
                ConnectivityAccessPolicy.ValidationMode.ActiveProbe);

            try
            {
                using (ConnectivityGate gate = new ConnectivityGate(status))
                {
                    ConnectivitySnapshot published = default;
                    gate.Changed += snapshot => published = snapshot;

                    IConnectivityGate.AccessResult result = await gate
                        .EvaluateAsync(policy);

                    Assert.That(
                        result.Decision,
                        Is.EqualTo(IConnectivityGate.AccessDecision.Degraded));
                    Assert.That(
                        published.State,
                        Is.EqualTo(ConnectivityState.ProbeFailed));
                    Assert.That(gate.Current, Is.EqualTo(published));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void Dispose_WhenMonitorChanges_NoLongerPublishes()
        {
            MutableNetworkStatus status = new MutableNetworkStatus(
                NetworkConnectionType.LocalAreaNetwork);
            MutableConnectivityMonitor monitor =
                new MutableConnectivityMonitor(default);
            ConnectivityGate gate = new ConnectivityGate(status, monitor);
            int changes = 0;
            gate.Changed += _ => changes++;

            gate.Dispose();
            monitor.Set(
                new ConnectivitySnapshot(
                    ConnectivityState.Online,
                    NetworkConnectionType.LocalAreaNetwork));

            Assert.That(changes, Is.Zero);
        }

        private static ConnectivityAccessPolicy CreatePolicy(
            ConnectivityAccessPolicy.AccessMode accessMode,
            ConnectivityAccessPolicy.ValidationMode validationMode)
        {
            ConnectivityAccessPolicy policy = ScriptableObject
                .CreateInstance<ConnectivityAccessPolicy>();
            SerializedObject serialized = new SerializedObject(policy);
            serialized.FindProperty("accessMode").enumValueIndex =
                (int)accessMode;
            serialized.FindProperty("validationMode").enumValueIndex =
                (int)validationMode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return policy;
        }

        private sealed class MutableNetworkStatus : INetworkStatus
        {
            public NetworkConnectionType ConnectionType { get; private set; }
            public bool HasNetworkInterface =>
                ConnectionType == NetworkConnectionType.Carrier ||
                ConnectionType == NetworkConnectionType.LocalAreaNetwork;

            public event Action<NetworkConnectionType> Changed
            {
                add { }
                remove { }
            }

            public MutableNetworkStatus(NetworkConnectionType connectionType)
            {
                ConnectionType = connectionType;
            }
        }

        internal sealed class MutableConnectivityMonitor : IConnectivityMonitor
        {
            public ConnectivitySnapshot Current { get; private set; }
            public int CheckCount { get; private set; }

            public event Action<ConnectivitySnapshot> Changed;

            public MutableConnectivityMonitor(ConnectivitySnapshot current)
            {
                Current = current;
            }

            public Task<ConnectivitySnapshot> CheckNowAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CheckCount++;
                return Task.FromResult(Current);
            }

            public void Set(ConnectivitySnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }
        }
    }
}
