using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.Connectivity;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Systems.Network;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class ApplicationConnectivityRequirementTests
    {
        private readonly List<UnityEngine.Object> _temporaryAssets =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _temporaryAssets.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _temporaryAssets[index]);
            }

            _temporaryAssets.Clear();
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Retry_WhenProbeBecomesOnline_CompletesRequirement()
        {
            return UniTask.ToCoroutine(async () =>
            {
                MutableGate gate = new MutableGate(CreateOfflineSnapshot());
                ApplicationConnectivityRequirement requirement =
                    new ApplicationConnectivityRequirement(gate);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.WaitUntilAllowedAsync(
                    CreateRequiredPolicy());
                Assert.That(requirement.IsVisible, Is.True);

                gate.RetryResult = CreateOnlineSnapshot();
                await requirement.RetryAsync();
                await waitTask;

                Assert.That(requirement.IsVisible, Is.False);
                Assert.That(requirement.IsChecking, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator ConnectivityChanged_WhenOnline_CompletesRequirement()
        {
            return UniTask.ToCoroutine(async () =>
            {
                MutableGate gate = new MutableGate(CreateOfflineSnapshot());
                ApplicationConnectivityRequirement requirement =
                    new ApplicationConnectivityRequirement(gate);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.WaitUntilAllowedAsync(
                    CreateRequiredPolicy());
                gate.Set(CreateOnlineSnapshot());
                await waitTask;

                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Wait_WhenCancelled_HidesRequirementAndCancels()
        {
            return UniTask.ToCoroutine(async () =>
            {
                MutableGate gate = new MutableGate(CreateOfflineSnapshot());
                ApplicationConnectivityRequirement requirement =
                    new ApplicationConnectivityRequirement(gate);
                await requirement.InitializeAsync();
                using CancellationTokenSource cancellation =
                    new CancellationTokenSource();

                UniTask waitTask = requirement.WaitUntilAllowedAsync(
                    CreateRequiredPolicy(),
                    cancellation.Token);
                cancellation.Cancel();

                bool cancelled = false;
                try
                {
                    await waitTask;
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }

                Assert.That(cancelled, Is.True);
                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        private ConnectivityAccessPolicy CreateRequiredPolicy()
        {
            ConnectivityAccessPolicy policy = ScriptableObject
                .CreateInstance<ConnectivityAccessPolicy>();
            _temporaryAssets.Add(policy);
            SerializedObject serialized = new SerializedObject(policy);
            serialized.FindProperty("accessMode").enumValueIndex =
                (int)ConnectivityAccessPolicy.AccessMode.OnlineRequired;
            serialized.FindProperty("validationMode").enumValueIndex =
                (int)ConnectivityAccessPolicy.ValidationMode.ActiveProbe;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return policy;
        }

        private static ConnectivitySnapshot CreateOfflineSnapshot()
        {
            return new ConnectivitySnapshot(
                ConnectivityState.ServiceUnavailable,
                NetworkConnectionType.LocalAreaNetwork,
                503);
        }

        private static ConnectivitySnapshot CreateOnlineSnapshot()
        {
            return new ConnectivitySnapshot(
                ConnectivityState.Online,
                NetworkConnectionType.LocalAreaNetwork,
                204);
        }

        private sealed class MutableGate : IConnectivityGate
        {
            public ConnectivitySnapshot Current { get; private set; }
            public ConnectivitySnapshot RetryResult { get; set; }

            public event Action<ConnectivitySnapshot> Changed;

            public MutableGate(ConnectivitySnapshot current)
            {
                Current = current;
                RetryResult = current;
            }

            public IConnectivityGate.AccessResult Evaluate(
                ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot)
            {
                return new IConnectivityGate.AccessResult(
                    snapshot.IsOnline
                        ? IConnectivityGate.AccessDecision.Allowed
                        : IConnectivityGate.AccessDecision.Blocked,
                    snapshot);
            }

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Current = RetryResult;
                return Task.FromResult(Evaluate(policy, Current));
            }

            public void Set(ConnectivitySnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }
        }
    }
}
