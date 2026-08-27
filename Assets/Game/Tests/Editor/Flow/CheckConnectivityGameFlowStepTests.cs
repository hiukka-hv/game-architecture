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

namespace Game.Flow.Tests
{
    public sealed class CheckConnectivityGameFlowStepTests
    {
        private const string StepPath =
            "Assets/Game/Configs/Flow/Steps/" +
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
                        new GameFlowContext(application.Services))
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
                        new GameFlowContext(application.Services))
                    .AsTask();
                Assert.That(requirement.WaitCount, Is.EqualTo(1));
            }
        }

        private static CheckConnectivityGameFlowStep LoadStep()
        {
            CheckConnectivityGameFlowStep step = AssetDatabase
                .LoadAssetAtPath<CheckConnectivityGameFlowStep>(StepPath);
            Assert.That(step, Is.Not.Null);
            return step;
        }

        private static IApplication BuildApplication(
            IConnectivityGate.AccessDecision decision,
            IApplicationConnectivityRequirement requirement = null)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IConnectivityGate>(
                new FixedGate(decision));
            builder.Services.AddSingleton<IApplicationConnectivityRequirement>(
                requirement ?? new RecordingRequirement());
            return builder.Build();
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
                return Task.FromResult(Evaluate(policy, Current));
            }
        }
    }
}
