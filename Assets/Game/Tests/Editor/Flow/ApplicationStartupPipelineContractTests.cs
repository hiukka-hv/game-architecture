using System.Collections.Generic;
using Game.Flow;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.GameFlow;

namespace Game.Flow.Tests
{
    [TestFixture]
    public sealed class ApplicationStartupPipelineContractTests
    {
        private const string PipelinePath =
            "Assets/Game/Configs/Flow/GameFlowPipelineConfig.asset";

        [Test]
        public void Pipeline_WhenConfigured_AppliesSettingsBeforeProviders()
        {
            GameFlowPipelineConfig pipeline =
                AssetDatabase.LoadAssetAtPath<GameFlowPipelineConfig>(
                    PipelinePath);

            Assert.That(
                pipeline,
                Is.Not.Null,
                $"Application startup pipeline was not found at '{PipelinePath}'.");

            Assert.DoesNotThrow(pipeline.Validate);

            IReadOnlyList<GameFlowPhase> phases = pipeline.Phases;

            Assert.That(
                PhaseNames(phases),
                Is.EqualTo(
                    new[]
                    {
                        "Splash",
                        "Prepare Loading",
                        "Enter Loading",
                        "Initialize Persistent",
                        "Load Local Guest Profile",
                        "Load Settings",
                        "Apply Saved Quality",
                        "Check Connectivity",
                        "Refresh Remote Config and Preload Initial Route",
                        "Initialize Privacy",
                        "Resolve Analytics Consent",
                        "Prepare Initial Route",
                        "Enter Initial Route",
                        "Start Optional Services"
                    }));

            AssertPhase<LoadSettingsGameFlowStep>(
                phases[5],
                GameFlowExecutionMode.Sequential);

            AssertPhase<LoadLocalGuestProfileGameFlowStep>(
                phases[4],
                GameFlowExecutionMode.Sequential);

            AssertPhase<
                EnterLoadingGameFlowStep,
                ReleaseInitialSceneGameFlowStep>(
                phases[2],
                GameFlowExecutionMode.Sequential);

            AssertPhase<ApplyQualityGameFlowStep>(
                phases[6],
                GameFlowExecutionMode.Sequential);

            AssertPhase<CheckConnectivityGameFlowStep>(
                phases[7],
                GameFlowExecutionMode.Sequential);

            AssertPhase<
                RefreshRemoteConfigGameFlowStep,
                LoadInitialRouteGameFlowStep>(
                phases[8],
                GameFlowExecutionMode.Parallel);

            AssertPhase<
                InitializePrivacyConsentGameFlowStep>(
                phases[9],
                GameFlowExecutionMode.Sequential);

            AssertPhase<ResolveAnalyticsConsentGameFlowStep>(
                phases[10],
                GameFlowExecutionMode.Sequential);

            AssertPhase<PrepareInitialRouteGameFlowStep>(
                phases[11],
                GameFlowExecutionMode.Sequential);

            AssertPhase<EnterInitialRouteGameFlowStep>(
                phases[12],
                GameFlowExecutionMode.Sequential);

            AssertPhase<StartOptionalServicesGameFlowStep>(
                phases[13],
                GameFlowExecutionMode.Sequential);
        }

        private static string[] PhaseNames(
            IReadOnlyList<GameFlowPhase> phases)
        {
            string[] names = new string[phases.Count];

            for (int index = 0; index < phases.Count; index++)
            {
                names[index] = phases[index].Name;
            }

            return names;
        }

        private static void AssertPhase<TStep>(
            GameFlowPhase phase,
            GameFlowExecutionMode executionMode)
            where TStep : GameFlowStep
        {
            Assert.That(phase.ExecutionMode, Is.EqualTo(executionMode));
            Assert.That(phase.Steps.Count, Is.EqualTo(1));
            Assert.That(phase.Steps[0], Is.TypeOf<TStep>());
        }

        private static void AssertPhase<TFirstStep, TSecondStep>(
            GameFlowPhase phase,
            GameFlowExecutionMode executionMode)
            where TFirstStep : GameFlowStep
            where TSecondStep : GameFlowStep
        {
            Assert.That(phase.ExecutionMode, Is.EqualTo(executionMode));
            Assert.That(phase.Steps.Count, Is.EqualTo(2));
            Assert.That(phase.Steps[0], Is.TypeOf<TFirstStep>());
            Assert.That(phase.Steps[1], Is.TypeOf<TSecondStep>());
        }

        private static void AssertPhase<
            TFirstStep,
            TSecondStep,
            TThirdStep>(
            GameFlowPhase phase,
            GameFlowExecutionMode executionMode)
            where TFirstStep : GameFlowStep
            where TSecondStep : GameFlowStep
            where TThirdStep : GameFlowStep
        {
            Assert.That(phase.ExecutionMode, Is.EqualTo(executionMode));
            Assert.That(phase.Steps.Count, Is.EqualTo(3));
            Assert.That(phase.Steps[0], Is.TypeOf<TFirstStep>());
            Assert.That(phase.Steps[1], Is.TypeOf<TSecondStep>());
            Assert.That(phase.Steps[2], Is.TypeOf<TThirdStep>());
        }
    }
}
