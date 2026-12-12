using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.Connectivity;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Network;
using Game.Tests;

namespace Game.Flow.Tests
{
    public sealed class CheckConnectivityGameFlowStepTests
    {
        private const string StepPath =
            "Assets/Game/Shell/Shared/Configs/Flow/Steps/" +
            "CheckConnectivityGameFlowStep.asset";

        [TestCase(IConnectivityGate.AccessDecision.Allowed)]
        [TestCase(IConnectivityGate.AccessDecision.Degraded)]
        public async Task Execute_WhenAccessCanContinue_Completes(
            IConnectivityGate.AccessDecision decision)
        {
            CheckConnectivityGameFlowStep step = LoadStep();
            using (IApplication application = BuildApplication(decision))
            {
                Assert.DoesNotThrow(step.Validate);
                await step.ExecuteAsync(
                        CreateContext(application))
                    .AsTask();
            }
        }

        [Test]
        public async Task Execute_WhenAccessBlocked_WaitsForApplicationRequirement()
        {
            CheckConnectivityGameFlowStep step = LoadStep();
            RecordingRequirement requirement = new RecordingRequirement();
            using (IApplication application = BuildApplication(
                       IConnectivityGate.AccessDecision.Blocked,
                       requirement))
            {
                await step.ExecuteAsync(
                        CreateContext(application))
                    .AsTask();
                Assert.That(requirement.WaitCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task Execute_WhenRequiredConnectivityUiIsMissing_DoesNotEvaluateGate()
        {
            CheckConnectivityGameFlowStep step = CreateStepForPolicy(
                ConnectivityAccessPolicy.AccessMode.OnlineRequired,
                out ConnectivityAccessPolicy policy);
            FixedGate gate = new FixedGate(
                IConnectivityGate.AccessDecision.Blocked);

            try
            {
                using (IApplication application = BuildApplicationWithoutRequirement(gate))
                {
                    InvalidOperationException failure = await AsyncAssert.ThrowsAsync<
                        InvalidOperationException>(async () =>
                            await step.ExecuteAsync(
                                    CreateContext(application))
                                .AsTask());

                    Assert.That(failure.Message,
                        Does.Contain(nameof(IApplicationConnectivityRequirement)));
                    Assert.That(gate.EvaluationCount, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [TestCase(ConnectivityAccessPolicy.AccessMode.OfflineCapable)]
        [TestCase(ConnectivityAccessPolicy.AccessMode.OnlinePreferred)]
        public async Task Execute_WhenBlockingUiIsNotRequired_EvaluatesWithoutIt(
            ConnectivityAccessPolicy.AccessMode accessMode)
        {
            CheckConnectivityGameFlowStep step = CreateStepForPolicy(
                accessMode,
                out ConnectivityAccessPolicy policy);
            FixedGate gate = new FixedGate(
                IConnectivityGate.AccessDecision.Degraded);

            try
            {
                using (IApplication application = BuildApplicationWithoutRequirement(gate))
                {
                    await step.ExecuteAsync(
                            CreateContext(application))
                        .AsTask();

                    Assert.That(gate.EvaluationCount, Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [TestCase(ConnectivityAccessPolicy.AccessMode.OfflineCapable)]
        [TestCase(ConnectivityAccessPolicy.AccessMode.OnlinePreferred)]
        public async Task Execute_WhenPolicyCannotBlock_DoesNotAwaitProbe(
            ConnectivityAccessPolicy.AccessMode accessMode)
        {
            CheckConnectivityGameFlowStep step = CreateStepForPolicy(
                accessMode,
                out ConnectivityAccessPolicy policy);
            FixedGate gate = new FixedGate(
                IConnectivityGate.AccessDecision.Degraded);

            try
            {
                using (IApplication application = BuildApplicationWithoutRequirement(gate))
                {
                    await step.ExecuteAsync(
                            CreateContext(application))
                        .AsTask();

                    Assert.That(gate.AsyncEvaluationCount, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public async Task Execute_WhenOnlineRequired_AwaitsProbe()
        {
            CheckConnectivityGameFlowStep step = CreateStepForPolicy(
                ConnectivityAccessPolicy.AccessMode.OnlineRequired,
                out ConnectivityAccessPolicy policy);
            FixedGate gate = new FixedGate(
                IConnectivityGate.AccessDecision.Allowed);

            try
            {
                using (IApplication application = BuildApplication(gate))
                {
                    await step.ExecuteAsync(
                            CreateContext(application))
                        .AsTask();

                    Assert.That(gate.AsyncEvaluationCount, Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        private static CheckConnectivityGameFlowStep LoadStep()
        {
            CheckConnectivityGameFlowStep step = AssetDatabase
                .LoadAssetAtPath<CheckConnectivityGameFlowStep>(StepPath);
            Assert.That(step, Is.Not.Null);
            return step;
        }

        private static GameFlowContext CreateContext(
            IApplication application)
        {
            return new GameFlowContext(
                application.Services,
                application.Services.GetRequiredService<
                    ISharedServiceProvider>());
        }

        private static CheckConnectivityGameFlowStep CreateStepForPolicy(
            ConnectivityAccessPolicy.AccessMode accessMode,
            out ConnectivityAccessPolicy policy)
        {
            CheckConnectivityGameFlowStep step =
                UnityEngine.Object.Instantiate(LoadStep());
            policy = ScriptableObject.CreateInstance<ConnectivityAccessPolicy>();

            SerializedObject policyObject = new SerializedObject(policy);
            policyObject.FindProperty("accessMode").enumValueIndex = (int)accessMode;
            policyObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject stepObject = new SerializedObject(step);
            stepObject.FindProperty("accessPolicy").objectReferenceValue = policy;
            stepObject.ApplyModifiedPropertiesWithoutUndo();

            return step;
        }

        private static IApplication BuildApplicationWithoutRequirement(
            FixedGate gate)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                new TestSharedServiceProvider(gate, null));
            return builder.Build();
        }

        private static IApplication BuildApplication(
            IConnectivityGate.AccessDecision decision,
            IApplicationConnectivityRequirement requirement = null)
        {
            return BuildApplication(
                new FixedGate(decision),
                requirement);
        }

        private static IApplication BuildApplication(
            FixedGate gate,
            IApplicationConnectivityRequirement requirement = null)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                new TestSharedServiceProvider(
                    gate,
                    requirement ?? new RecordingRequirement()));
            return builder.Build();
        }

        private sealed class TestSharedServiceProvider :
            ISharedServiceProvider
        {
            private readonly IConnectivityGate _gate;
            private readonly IApplicationConnectivityRequirement _requirement;

            public TestSharedServiceProvider(
                IConnectivityGate gate,
                IApplicationConnectivityRequirement requirement)
            {
                _gate = gate;
                _requirement = requirement;
            }

            public object GetService(Type serviceType)
            {
                if (serviceType == typeof(IConnectivityGate))
                {
                    return _gate;
                }

                return serviceType ==
                       typeof(IApplicationConnectivityRequirement)
                    ? _requirement
                    : null;
            }
        }

        private sealed class RecordingRequirement :
            IApplicationConnectivityRequirement
        {
            public bool IsVisible => false;
            public bool IsChecking => false;
            public int WaitCount { get; private set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public UniTask WaitUntilAllowedAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WaitCount++;
                return UniTask.CompletedTask;
            }

            public UniTask RetryAsync() => UniTask.CompletedTask;
        }

        private sealed class FixedGate : IConnectivityGate
        {
            private readonly IConnectivityGate.AccessDecision _decision;

            public int EvaluationCount { get; private set; }

            public int AsyncEvaluationCount { get; private set; }

            public ConnectivitySnapshot Current => new ConnectivitySnapshot(
                _decision == IConnectivityGate.AccessDecision.Allowed
                    ? ConnectivityState.Online
                    : ConnectivityState.ServiceUnavailable,
                NetworkConnectionType.LocalAreaNetwork);

            public event Action<ConnectivitySnapshot> Changed
            {
                add { }
                remove { }
            }

            public FixedGate(IConnectivityGate.AccessDecision decision)
            {
                _decision = decision;
            }

            public IConnectivityGate.AccessResult Evaluate(
                ConnectivityAccessPolicy policy,
                ConnectivitySnapshot snapshot)
            {
                EvaluationCount++;
                return new IConnectivityGate.AccessResult(
                    _decision,
                    snapshot,
                    "backend unavailable");
            }

            public Task<IConnectivityGate.AccessResult> EvaluateAsync(
                ConnectivityAccessPolicy policy,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AsyncEvaluationCount++;
                return Task.FromResult(Evaluate(policy, Current));
            }
        }
    }
}
