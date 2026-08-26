using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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
        public void Execute_WhenAccessBlocked_ThrowsActionableFailure()
        {
            CheckConnectivityGameFlowStep step = LoadStep();
            using (IApplication application = BuildApplication(
                       IConnectivityGate.AccessDecision.Blocked))
            {
                Assert.That(
                    async () => await step.ExecuteAsync(
                            new GameFlowContext(application.Services))
                        .AsTask(),
                    Throws.TypeOf<InvalidOperationException>()
                        .With.Message.EqualTo("backend unavailable"));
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
            IConnectivityGate.AccessDecision decision)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IConnectivityGate>(
                new FixedGate(decision));
            return builder.Build();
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
