using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Analytics.Consent;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;

namespace Game.Flow.Tests
{
    public sealed class ResolveAnalyticsConsentGameFlowStepTests
    {
        private const string StepPath =
            "Assets/Game/Shell/Shared/Configs/Flow/Steps/" +
            "ResolveAnalyticsConsentGameFlowStep.asset";

        [TestCase(false)]
        [TestCase(true)]
        public async Task Execute_WhenConsentIsOptional_UsesRequirement(
            bool isEnabled)
        {
            ResolveAnalyticsConsentGameFlowStep step = AssetDatabase
                .LoadAssetAtPath<ResolveAnalyticsConsentGameFlowStep>(
                    StepPath);
            Assert.That(step, Is.Not.Null);
            var requirement = new RecordingRequirement(isEnabled);
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                new TestSharedServiceProvider(requirement));

            using (IApplication application = builder.Build())
            {
                await step.ExecuteAsync(
                        new GameFlowContext(
                            application.Services,
                            application.Services.GetRequiredService<
                                ISharedServiceProvider>()))
                    .AsTask();
            }

            Assert.That(
                requirement.EnsureCount,
                Is.EqualTo(isEnabled ? 1 : 0));
        }

        private sealed class TestSharedServiceProvider :
            ISharedServiceProvider
        {
            private readonly IAnalyticsConsentRequirement _requirement;

            public TestSharedServiceProvider(
                IAnalyticsConsentRequirement requirement)
            {
                _requirement = requirement;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(IAnalyticsConsentRequirement)
                    ? _requirement
                    : null;
            }
        }

        private sealed class RecordingRequirement :
            IAnalyticsConsentRequirement
        {
            public bool IsEnabled { get; }
            public bool IsVisible => false;
            public bool IsSubmitting => false;
            public int EnsureCount { get; private set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public RecordingRequirement(bool isEnabled)
            {
                IsEnabled = isEnabled;
            }

            public UniTask EnsureDecisionAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureCount++;
                return UniTask.CompletedTask;
            }

            public UniTask GrantAsync() => UniTask.CompletedTask;

            public UniTask DenyAsync() => UniTask.CompletedTask;
        }
    }
}
