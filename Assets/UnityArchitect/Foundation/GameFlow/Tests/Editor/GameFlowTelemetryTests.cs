using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowTelemetryTests
    {
        private readonly List<UnityEngine.Object> _createdObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _createdObjects[index]);
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Snapshots_BeforeRun_AreDeterministicAndReadOnly()
        {
            SnapshotProgressStep step =
                CreateAsset<SnapshotProgressStep>();
            step.name = "Snapshot";

            using (IApplication application = BuildApplication(step))
            {
                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                IGameFlowProgress progressService = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                GameFlowProgressSnapshot progress =
                    progressService.GetSnapshot();
                GameFlowDisplayProgressSnapshot displayProgress =
                    progressService.GetDisplaySnapshot();

                Assert.That(
                    diagnostics.State,
                    Is.EqualTo(GameFlowRunState.NotStarted));
                Assert.That(diagnostics.StartedAtUtc, Is.Null);
                Assert.That(diagnostics.Duration, Is.EqualTo(TimeSpan.Zero));
                Assert.That(diagnostics.Error, Is.Empty);
                Assert.That(diagnostics.Steps, Is.Empty);
                Assert.That(diagnostics.Performance.SampledFrameCount, Is.Zero);
                Assert.That(diagnostics.Performance.HasMainThreadSamples, Is.False);
                Assert.That(diagnostics.Performance.HasGcSamples, Is.False);

                Assert.That(progress.OverallProgress, Is.Zero);
                Assert.That(progress.CurrentOperation, Is.Empty);
                Assert.That(progress.CurrentMessage, Is.Empty);
                Assert.That(progress.Entries, Is.Empty);
                Assert.That(displayProgress.OverallProgress, Is.Zero);
                Assert.That(displayProgress.CurrentOperation, Is.Empty);
                Assert.That(displayProgress.CurrentMessage, Is.Empty);

                application.Services.GetRequiredService<IGameFlow>();
                GameFlowProgressSnapshot initializedProgress =
                    progressService.GetSnapshot();

                Assert.That(progress.Entries, Is.Empty);
                Assert.That(
                    initializedProgress.Entries,
                    Has.Count.EqualTo(1));
                Assert.That(
                    initializedProgress.Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Pending));
                Assert.That(initializedProgress.Entries[0].Progress, Is.Zero);

                IList<GameFlowStepDiagnostic> diagnosticEntries =
                    (IList<GameFlowStepDiagnostic>)diagnostics.Steps;
                IList<GameFlowProgressEntry> progressEntries =
                    (IList<GameFlowProgressEntry>)initializedProgress.Entries;

                Assert.That(diagnosticEntries.IsReadOnly, Is.True);
                Assert.That(progressEntries.IsReadOnly, Is.True);
                Assert.Throws<NotSupportedException>(
                    () => diagnosticEntries.Add(null));
                Assert.Throws<NotSupportedException>(
                    () => progressEntries.Add(null));
            }
        }

        [Test]
        public async Task RunAsync_WhenProgressRegresses_PreservesDetachedMonotonicSnapshots()
        {
            SnapshotProgressStep step =
                CreateAsset<SnapshotProgressStep>();
            step.name = "Snapshot";

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(step.FirstSnapshot, Is.Not.Null);
                Assert.That(step.SecondSnapshot, Is.Not.Null);
                Assert.That(
                    step.FirstDisplaySnapshot.OverallProgress,
                    Is.EqualTo(0.6f));
                Assert.That(
                    step.FirstDisplaySnapshot.CurrentOperation,
                    Is.EqualTo("Startup / Snapshot"));
                Assert.That(
                    step.FirstDisplaySnapshot.CurrentMessage,
                    Is.EqualTo("Loading"));
                Assert.That(
                    step.FirstSnapshot.Entries[0].Progress,
                    Is.EqualTo(0.6f));
                Assert.That(
                    step.FirstSnapshot.Entries[0].Message,
                    Is.EqualTo("Loading"));
                Assert.That(
                    step.SecondSnapshot.Entries[0].Progress,
                    Is.EqualTo(0.6f));
                Assert.That(
                    step.SecondSnapshot.Entries[0].Message,
                    Is.EqualTo("Still loading"));
                Assert.That(
                    step.SecondDisplaySnapshot.OverallProgress,
                    Is.EqualTo(0.6f));
                Assert.That(
                    step.SecondDisplaySnapshot.CurrentMessage,
                    Is.EqualTo("Still loading"));

                GameFlowProgressSnapshot progress = application.Services
                    .GetRequiredService<IGameFlowProgress>()
                    .GetSnapshot();
                Assert.That(progress.OverallProgress, Is.EqualTo(1f));
                Assert.That(progress.CurrentOperation, Is.Empty);
                Assert.That(progress.CurrentMessage, Is.Empty);
                Assert.That(
                    progress.Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Completed));
                Assert.That(progress.Entries[0].Progress, Is.EqualTo(1f));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                Assert.That(
                    diagnostics.State,
                    Is.EqualTo(GameFlowRunState.Succeeded));
                Assert.That(diagnostics.StartedAtUtc, Is.Not.Null);
                Assert.That(diagnostics.Duration, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
                Assert.That(diagnostics.Error, Is.Empty);
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(
                    diagnostics.Steps[0].State,
                    Is.EqualTo(GameFlowStepState.Succeeded));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("complete"));
                Assert.That(diagnostics.Steps[0].Error, Is.Empty);
            }
        }

        [Test]
        public void PerformanceSnapshot_WhenFramesAreRecorded_AggregatesLocalSamples()
        {
            Type diagnosticsType = typeof(IGameFlowDiagnostics)
                .Assembly
                .GetType("UnityArchitect.GameFlow.GameFlowDiagnostics");
            Assert.That(diagnosticsType, Is.Not.Null);
            object diagnostics =
                Activator.CreateInstance(diagnosticsType, true);
            Assert.That(diagnostics, Is.Not.Null);

            Invoke(diagnostics, "BeginRun");
            Invoke(
                diagnostics,
                "RecordPerformanceFrame",
                true,
                16666667L,
                true,
                10L);
            Invoke(
                diagnostics,
                "RecordPerformanceFrame",
                true,
                16666668L,
                true,
                -5L);
            Invoke(
                diagnostics,
                "RecordPerformanceFrame",
                true,
                33333334L,
                true,
                long.MaxValue);
            Invoke(
                diagnostics,
                "RecordPerformanceFrame",
                false,
                -1L,
                false,
                -1L);

            GameFlowPerformanceSnapshot performance =
                ((IGameFlowDiagnostics)diagnostics)
                    .GetSnapshot()
                    .Performance;

            Assert.That(performance.SampledFrameCount, Is.EqualTo(4));
            Assert.That(performance.MainThreadSampleCount, Is.EqualTo(3));
            Assert.That(
                performance.MaximumMainThreadMilliseconds,
                Is.EqualTo(33.333334d).Within(0.000001d));
            Assert.That(performance.FramesOverTargetBudget, Is.EqualTo(2));
            Assert.That(performance.FramesOverHitchBudget, Is.EqualTo(1));
            Assert.That(performance.GcSampleCount, Is.EqualTo(3));
            Assert.That(
                performance.TotalGcAllocatedBytes,
                Is.EqualTo(long.MaxValue));
            Assert.That(
                performance.MaximumGcAllocatedBytes,
                Is.EqualTo(long.MaxValue));
            Assert.That(performance.HasMainThreadSamples, Is.True);
            Assert.That(performance.HasGcSamples, Is.True);
        }

        [Test]
        public async Task Changed_WhenReportIsDuplicate_NotifiesOnceAndIsolatesListenerFailure()
        {
            DuplicateProgressStep step =
                CreateAsset<DuplicateProgressStep>();
            step.name = "Duplicate";

            using (IApplication application = BuildApplication(step))
            {
                IGameFlowProgress progress = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                int healthyListenerCalls = 0;
                Action failingListener =
                    () => throw new InvalidOperationException(
                        "telemetry listener failed");
                Action healthyListener =
                    () => healthyListenerCalls++;

                for (int index = 0; index < 4; index++)
                {
                    LogAssert.Expect(
                        LogType.Exception,
                        new Regex(
                            "telemetry listener failed",
                            RegexOptions.Singleline));
                }

                progress.Changed += failingListener;
                progress.Changed += healthyListener;

                try
                {
                    await application.Services
                        .GetRequiredService<IGameFlow>()
                        .RunAsync()
                        .AsTask();
                }
                finally
                {
                    progress.Changed -= healthyListener;
                    progress.Changed -= failingListener;
                }

                Assert.That(healthyListenerCalls, Is.EqualTo(4));
                Assert.That(
                    progress.GetSnapshot().Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Completed));
            }
        }

        [Test]
        public async Task ReportProgress_WhenValueIsInvalid_RejectsBeforeMutation()
        {
            InvalidProgressStep step =
                CreateAsset<InvalidProgressStep>();
            step.name = "InvalidProgress";

            using (IApplication application = BuildApplication(step))
            {
                await application.Services
                    .GetRequiredService<IGameFlow>()
                    .RunAsync()
                    .AsTask();

                Assert.That(step.Failures, Has.Count.EqualTo(5));
                Assert.That(
                    step.Failures,
                    Has.All.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(
                    step.BeforeInvalid.Entries[0].Progress,
                    Is.Zero);
                Assert.That(
                    step.AfterInvalid.Entries[0].Progress,
                    Is.Zero);
                Assert.That(
                    step.BeforeInvalid.Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Running));
                Assert.That(
                    step.AfterInvalid.Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Running));
                Assert.That(
                    step.AfterInvalid.Entries[0].Message,
                    Is.Empty);
            }
        }

        private IApplication BuildApplication(
            params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(
                phase,
                "executionMode",
                GameFlowExecutionMode.Sequential);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline =
                CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private TAsset CreateAsset<TAsset>()
            where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetField<TTarget, TValue>(
            TTarget target,
            string fieldName,
            TValue value)
        {
            FieldInfo field = typeof(TTarget).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(
                field,
                Is.Not.Null,
                $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private static object Invoke(
            object target,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public);

            Assert.That(
                method,
                Is.Not.Null,
                $"Expected runtime method '{methodName}'.");
            return method.Invoke(target, arguments);
        }

        private sealed class SnapshotProgressStep : GameFlowStep
        {
            public GameFlowProgressSnapshot FirstSnapshot { get; private set; }

            public GameFlowProgressSnapshot SecondSnapshot { get; private set; }

            public GameFlowDisplayProgressSnapshot FirstDisplaySnapshot
            {
                get;
                private set;
            }

            public GameFlowDisplayProgressSnapshot SecondDisplaySnapshot
            {
                get;
                private set;
            }

            public override UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IGameFlowProgress progress =
                    context.GetRequiredService<IGameFlowProgress>();

                context.ReportProgress(0.6f, "Loading");
                FirstSnapshot = progress.GetSnapshot();
                FirstDisplaySnapshot = progress.GetDisplaySnapshot();
                context.ReportProgress(0.2f, "Still loading");
                SecondSnapshot = progress.GetSnapshot();
                SecondDisplaySnapshot = progress.GetDisplaySnapshot();

                return UniTask.CompletedTask;
            }
        }

        private sealed class DuplicateProgressStep : GameFlowStep
        {
            public override UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                context.ReportProgress(0.5f, "Loading");
                context.ReportProgress(0.5f, "Loading");
                return UniTask.CompletedTask;
            }
        }

        private sealed class InvalidProgressStep : GameFlowStep
        {
            public List<Exception> Failures { get; } =
                new List<Exception>();

            public GameFlowProgressSnapshot BeforeInvalid { get; private set; }

            public GameFlowProgressSnapshot AfterInvalid { get; private set; }

            public override UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IGameFlowProgress progress =
                    context.GetRequiredService<IGameFlowProgress>();
                BeforeInvalid = progress.GetSnapshot();

                float[] invalidValues =
                {
                    float.NaN,
                    float.PositiveInfinity,
                    float.NegativeInfinity,
                    -0.01f,
                    1.01f
                };

                for (int index = 0; index < invalidValues.Length; index++)
                {
                    try
                    {
                        context.ReportProgress(
                            invalidValues[index],
                            "Invalid");
                    }
                    catch (Exception exception)
                    {
                        Failures.Add(exception);
                    }
                }

                AfterInvalid = progress.GetSnapshot();
                return UniTask.CompletedTask;
            }
        }
    }
}
