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
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(_createdObjects[index]);
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Snapshots_BeforeRun_AreDeterministicAndReadOnly()
        {
            SnapshotProgressStep step = CreateAsset<SnapshotProgressStep>();
            step.name = "Snapshot";

            using (IApplication application = BuildApplication(step))
            {
                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                IGameFlowProgress progressService = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                GameFlowProgressSnapshot progress = progressService.GetSnapshot();
                GameFlowDisplayProgressSnapshot displayProgress = progressService.GetDisplaySnapshot();

                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.NotStarted));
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
                GameFlowProgressSnapshot initializedProgress = progressService.GetSnapshot();

                Assert.That(progress.Entries, Is.Empty);
                Assert.That(initializedProgress.Entries, Has.Count.EqualTo(1));
                Assert.That(initializedProgress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Pending));
                Assert.That(initializedProgress.Entries[0].Progress, Is.Zero);

                IList<GameFlowStepDiagnostic> diagnosticEntries = (IList<GameFlowStepDiagnostic>)diagnostics.Steps;
                IList<GameFlowProgressEntry> progressEntries = (IList<GameFlowProgressEntry>)initializedProgress.Entries;

                Assert.That(diagnosticEntries.IsReadOnly, Is.True);
                Assert.That(progressEntries.IsReadOnly, Is.True);
                Assert.Throws<NotSupportedException>(() => diagnosticEntries.Add(null));
                Assert.Throws<NotSupportedException>(() => progressEntries.Add(null));
            }
        }

        [Test]
        public async Task RunAsync_WhenProgressRegresses_PreservesDetachedMonotonicSnapshots()
        {
            SnapshotProgressStep step = CreateAsset<SnapshotProgressStep>();
            step.name = "Snapshot";

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(step.FirstSnapshot, Is.Not.Null);
                Assert.That(step.SecondSnapshot, Is.Not.Null);
                Assert.That(step.FirstDisplaySnapshot.OverallProgress, Is.EqualTo(0.6f));
                Assert.That(step.FirstDisplaySnapshot.CurrentOperation, Is.EqualTo("Startup / Snapshot"));
                Assert.That(step.FirstDisplaySnapshot.CurrentMessage, Is.EqualTo("Loading"));
                Assert.That(step.FirstSnapshot.Entries[0].Progress, Is.EqualTo(0.6f));
                Assert.That(step.FirstSnapshot.Entries[0].Message, Is.EqualTo("Loading"));
                Assert.That(step.SecondSnapshot.Entries[0].Progress, Is.EqualTo(0.6f));
                Assert.That(step.SecondSnapshot.Entries[0].Message, Is.EqualTo("Still loading"));
                Assert.That(step.SecondDisplaySnapshot.OverallProgress, Is.EqualTo(0.6f));
                Assert.That(step.SecondDisplaySnapshot.CurrentMessage, Is.EqualTo("Still loading"));

                GameFlowProgressSnapshot progress = application.Services
                    .GetRequiredService<IGameFlowProgress>()
                    .GetSnapshot();
                Assert.That(progress.OverallProgress, Is.EqualTo(1f));
                Assert.That(progress.CurrentOperation, Is.Empty);
                Assert.That(progress.CurrentMessage, Is.Empty);
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Completed));
                Assert.That(progress.Entries[0].Progress, Is.EqualTo(1f));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Succeeded));
                Assert.That(diagnostics.StartedAtUtc, Is.Not.Null);
                Assert.That(diagnostics.Duration, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
                Assert.That(diagnostics.Error, Is.Empty);
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Succeeded));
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
            object diagnostics = Activator.CreateInstance(diagnosticsType, true);
            Assert.That(diagnostics, Is.Not.Null);

            Invoke(diagnostics, "BeginRun");
            Invoke(diagnostics, "RecordPerformanceFrame", true, 16666667L, true, 10L);
            Invoke(diagnostics, "RecordPerformanceFrame", true, 16666668L, true, -5L);
            Invoke(diagnostics, "RecordPerformanceFrame", true, 33333334L, true, long.MaxValue);
            Invoke(diagnostics, "RecordPerformanceFrame", false, -1L, false, -1L);

            GameFlowPerformanceSnapshot performance = ((IGameFlowDiagnostics)diagnostics)
                    .GetSnapshot()
                    .Performance;

            Assert.That(performance.SampledFrameCount, Is.EqualTo(4));
            Assert.That(performance.MainThreadSampleCount, Is.EqualTo(3));
            Assert.That(performance.MaximumMainThreadMilliseconds, Is.EqualTo(33.333334d).Within(0.000001d));
            Assert.That(performance.FramesOverTargetBudget, Is.EqualTo(2));
            Assert.That(performance.FramesOverHitchBudget, Is.EqualTo(1));
            Assert.That(performance.GcSampleCount, Is.EqualTo(3));
            Assert.That(performance.TotalGcAllocatedBytes, Is.EqualTo(long.MaxValue));
            Assert.That(performance.MaximumGcAllocatedBytes, Is.EqualTo(long.MaxValue));
            Assert.That(performance.HasMainThreadSamples, Is.True);
            Assert.That(performance.HasGcSamples, Is.True);
        }

        [Test]
        public async Task Changed_WhenReportIsDuplicate_NotifiesOnceAndIsolatesListenerFailure()
        {
            DuplicateProgressStep step = CreateAsset<DuplicateProgressStep>();
            step.name = "Duplicate";

            using (IApplication application = BuildApplication(step))
            {
                IGameFlowProgress progress = application.Services
                    .GetRequiredService<IGameFlowProgress>();
                int healthyListenerCalls = 0;
                Action failingListener =
                    () => throw new InvalidOperationException("telemetry listener failed");
                Action healthyListener = () => healthyListenerCalls++;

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
                Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Completed));
            }
        }

        [Test]
        public async Task ReportProgress_WhenValueIsInvalid_RejectsBeforeMutation()
        {
            InvalidProgressStep step = CreateAsset<InvalidProgressStep>();
            step.name = "InvalidProgress";

            using (IApplication application = BuildApplication(step))
            {
                await application.Services
                    .GetRequiredService<IGameFlow>()
                    .RunAsync()
                    .AsTask();

                Assert.That(step.Failures, Has.Count.EqualTo(5));
                Assert.That(step.Failures, Has.All.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(step.BeforeInvalid.Entries[0].Progress, Is.Zero);
                Assert.That(step.AfterInvalid.Entries[0].Progress, Is.Zero);
                Assert.That(step.BeforeInvalid.Entries[0].State, Is.EqualTo(GameFlowProgressState.Running));
                Assert.That(step.AfterInvalid.Entries[0].State, Is.EqualTo(GameFlowProgressState.Running));
                Assert.That(step.AfterInvalid.Entries[0].Message, Is.Empty);
            }
        }

        [Test]
        public async Task Retry_WhenOldContextReportsDuringNotificationAndNextAttempt_IgnoresStaleReports()
        {
            ContextStep step = CreateAsset<ContextStep>();
            step.name = "Retry";
            SetField<GameFlowStep, GameFlowFailureMode>(step, "failureMode", GameFlowFailureMode.RetryThenAbort);
            SetField<GameFlowStep, int>(step, "maxRetryCount", 1);
            GameFlowContext first = null;
            GameFlowContext second = null;
            IGameFlowProgress progress = null;
            GameFlowProgressEntry notificationBefore = null;
            GameFlowProgressEntry notificationAfter = null;
            int notificationChanges = 0;
            CallbackFailureHandler handler = new CallbackFailureHandler
            {
                OnFailure = () =>
                {
                    notificationBefore = progress.GetSnapshot().Entries[0];
                    Action listener = () => notificationChanges++;
                    progress.Changed += listener;
                    try
                    {
                        first.ReportProgress(0.95f, "stale notification");
                        notificationAfter = progress.GetSnapshot().Entries[0];
                    }
                    finally
                    {
                        progress.Changed -= listener;
                    }
                }
            };

            step.Execute = (context, token) =>
            {
                if (first == null)
                {
                    first = context;
                    first.ReportProgress(0.25f, "first");
                    throw new InvalidOperationException("retry requested");
                }

                second = context;
                Assert.That(progress.GetSnapshot().Entries[0].Progress, Is.Zero);
                AssertReportIgnored(first, progress, 0);
                second.ReportProgress(0.4f, "current");
                Assert.That(progress.GetSnapshot().Entries[0].Progress, Is.EqualTo(0.4f));
                Assert.That(progress.GetSnapshot().Entries[0].Message, Is.EqualTo("current"));
                return UniTask.CompletedTask;
            };

            ExpectFailureWarning(step.name, "retry");
            using (IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, handler, step))
            {
                progress = application.Services.GetRequiredService<IGameFlowProgress>();
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                await flow.RunAsync().AsTask();

                Assert.That(step.ExecutionCount, Is.EqualTo(2));
                Assert.That(handler.CallCount, Is.EqualTo(1));
                Assert.That(notificationBefore, Is.Not.Null);
                Assert.That(notificationAfter, Is.Not.Null);
                Assert.That(notificationAfter.Progress, Is.EqualTo(notificationBefore.Progress));
                Assert.That(notificationAfter.Message, Is.EqualTo(notificationBefore.Message));
                Assert.That(notificationAfter.State, Is.EqualTo(notificationBefore.State));
                Assert.That(notificationChanges, Is.Zero);
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Completed));
                AssertReportIgnored(first, progress, 0);
                AssertReportIgnored(second, progress, 0);
                Assert.Throws<ArgumentOutOfRangeException>(() => first.ReportProgress(float.NaN));
            }
        }

        [Test]
        public async Task Retry_WhenOldContextReportsDuringDelay_DoesNotMutateProgress()
        {
            ContextStep step = CreateAsset<ContextStep>();
            step.name = "RetryDelay";
            SetField<GameFlowStep, GameFlowFailureMode>(step, "failureMode", GameFlowFailureMode.RetryThenAbort);
            SetField<GameFlowStep, int>(step, "maxRetryCount", 1);
            SetField<GameFlowStep, float>(step, "retryDelaySeconds", 5f);
            GameFlowContext retained = null;
            step.Execute = (context, token) =>
            {
                retained = context;
                context.ReportProgress(0.2f, "first");
                throw new InvalidOperationException("retry delay requested");
            };
            CallbackFailureHandler handler = new CallbackFailureHandler();
            ExpectFailureWarning(step.name, "retry");

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, handler, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();
                bool observedCancellation = false;
                try
                {
                    await WaitForAsync(() => handler.CallCount > 0);
                    Assert.That(handler.CallCount, Is.EqualTo(1));
                    Assert.That(run.IsCompleted, Is.False);
                    Assert.That(step.ExecutionCount, Is.EqualTo(1));
                    Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Running));
                    AssertReportIgnored(retained, progress, 0);
                }
                finally
                {
                    cancellation.Cancel();
                    try
                    {
                        await run;
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        observedCancellation = true;
                    }
                }

                Assert.That(observedCancellation, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Cancelled));
                AssertReportIgnored(retained, progress, 0);
            }
        }

        [Test]
        public async Task Cancellation_WhenRetainedContextReportsAfterSettlement_IgnoresReport()
        {
            ContextStep step = CreateAsset<ContextStep>();
            step.name = "Cancelled";
            TaskCompletionSource<bool> release = CreateCompletionSource();
            GameFlowContext retained = null;
            step.Execute = (context, token) =>
            {
                retained = context;
                context.ReportProgress(0.3f, "running");
                return release.Task.AsUniTask();
            };

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();
                cancellation.Cancel();
                release.TrySetResult(true);
                OperationCanceledException actual = null;
                try
                {
                    await run;
                }
                catch (OperationCanceledException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.CancellationToken, Is.EqualTo(cancellation.Token));
                Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Cancelled));
                AssertReportIgnored(retained, progress, 0);
            }
        }

        [Test]
        public async Task Timeout_WhenRetainedCleanupReportsAfterGrace_IgnoresProgressButKeepsServices()
        {
            ContextStep step = CreateAsset<ContextStep>();
            step.name = "RetainedCleanup";
            SetField<GameFlowStep, float>(step, "timeoutSeconds", 0.05f);
            TaskCompletionSource<bool> release = CreateCompletionSource();
            TaskCompletionSource<bool> failed = CreateCompletionSource();
            GameFlowContext retained = null;
            step.Execute = (context, token) =>
            {
                retained = context;
                context.ReportProgress(0.2f, "running");
                return release.Task.AsUniTask();
            };
            LogAssert.Expect(LogType.Warning, new Regex("'RetainedCleanup' ignored cancellation .* was abandoned"));
            ExpectFailureWarning(step.name, "abort");
            LogAssert.Expect(LogType.Warning, "Abandoned game flow step 'RetainedCleanup' finished after its timeout.");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                void OnChanged()
                {
                    if (progress.GetSnapshot().Entries[0].State == GameFlowProgressState.Failed)
                    {
                        failed.TrySetResult(true);
                    }
                }

                progress.Changed += OnChanged;
                Task run = flow.RunAsync().AsTask();
                GameFlowStepException actual = null;
                try
                {
                    await failed.Task;
                    Assert.That(run.IsCompleted, Is.False);
                    Assert.That(retained.GetRequiredService<IGameFlowProgress>(), Is.SameAs(progress));
                    AssertReportIgnored(retained, progress, 0);
                }
                finally
                {
                    progress.Changed -= OnChanged;
                    release.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception)
                    {
                        actual = exception;
                    }
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.TypeOf<GameFlowStepTimeoutException>());
                Assert.That(((GameFlowStepTimeoutException)actual.InnerException).AttemptAbandoned, Is.True);
                AssertReportIgnored(retained, progress, 0);
            }
        }

        [Test]
        public async Task Parallel_WhenOneReporterCloses_OtherAttemptStillReports()
        {
            ContextStep first = CreateAsset<ContextStep>();
            first.name = "First";
            ContextStep second = CreateAsset<ContextStep>();
            second.name = "Second";
            TaskCompletionSource<bool> firstRelease = CreateCompletionSource();
            TaskCompletionSource<bool> secondRelease = CreateCompletionSource();
            TaskCompletionSource<bool> firstCompleted = CreateCompletionSource();
            GameFlowContext firstContext = null;
            GameFlowContext secondContext = null;
            first.Execute = (context, token) =>
            {
                firstContext = context;
                return firstRelease.Task.AsUniTask();
            };
            second.Execute = (context, token) =>
            {
                secondContext = context;
                return secondRelease.Task.AsUniTask();
            };

            using (IApplication application = BuildApplication(GameFlowExecutionMode.Parallel, null, first, second))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                void OnChanged()
                {
                    if (progress.GetSnapshot().Entries[0].State == GameFlowProgressState.Completed)
                    {
                        firstCompleted.TrySetResult(true);
                    }
                }

                progress.Changed += OnChanged;
                Task run = flow.RunAsync().AsTask();
                try
                {
                    firstRelease.TrySetResult(true);
                    await firstCompleted.Task;
                    Assert.That(run.IsCompleted, Is.False);
                    AssertReportIgnored(firstContext, progress, 0);
                    secondContext.ReportProgress(0.6f, "second active");
                    GameFlowProgressSnapshot snapshot = progress.GetSnapshot();
                    Assert.That(snapshot.Entries[0].State, Is.EqualTo(GameFlowProgressState.Completed));
                    Assert.That(snapshot.Entries[1].Progress, Is.EqualTo(0.6f));
                    Assert.That(snapshot.Entries[1].Message, Is.EqualTo("second active"));
                    Assert.That(snapshot.Entries[1].State, Is.EqualTo(GameFlowProgressState.Running));
                }
                finally
                {
                    progress.Changed -= OnChanged;
                    firstRelease.TrySetResult(true);
                    secondRelease.TrySetResult(true);
                    await run;
                }

                Assert.That(flow.IsCompleted, Is.True);
                AssertReportIgnored(secondContext, progress, 1);
            }
        }

        private static void AssertReportIgnored(GameFlowContext context, IGameFlowProgress progress, int index)
        {
            Assert.That(context, Is.Not.Null);
            GameFlowProgressEntry before = progress.GetSnapshot().Entries[index];
            int changedCount = 0;
            Action listener = () => changedCount++;
            progress.Changed += listener;
            try
            {
                context.ReportProgress(0.95f, "stale report");
            }
            finally
            {
                progress.Changed -= listener;
            }

            GameFlowProgressEntry after = progress.GetSnapshot().Entries[index];
            Assert.That(after.Progress, Is.EqualTo(before.Progress));
            Assert.That(after.Message, Is.EqualTo(before.Message));
            Assert.That(after.State, Is.EqualTo(before.State));
            Assert.That(changedCount, Is.Zero);
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static void ExpectFailureWarning(string stepName, string action)
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex($"Game flow phase 'Startup', step '{stepName}'.*action: {action}", RegexOptions.Singleline));
        }

        private IApplication BuildApplication(params GameFlowStep[] steps)
        {
            return BuildApplication(GameFlowExecutionMode.Sequential, null, steps);
        }

        private IApplication BuildApplication(GameFlowExecutionMode mode, IGameFlowFailureHandler handler, params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", mode);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            if (handler != null)
            {
                builder.Services.AddSingletonToCollection<IGameFlowFailureHandler>(handler);
            }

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

        private static void SetField<TTarget, TValue>(TTarget target, string fieldName, TValue value)
        {
            FieldInfo field = typeof(TTarget).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(
                field,
                Is.Not.Null,
                $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        [TestCase(float.Epsilon, 0.5f)]
        [TestCase(float.MaxValue, 0.5f)]
        public void WeightedProgress_PreservesPrecisionAndSnapshotAgreement(float weight, float value)
        {
            object progress = CreateTelemetry("GameFlowProgress");
            int id = (int)Invoke(progress, "Register", "Phase", "Step", weight);
            Invoke(progress, "BeginRun");
            Invoke(progress, "Begin", id, 1);
            Invoke(progress, "Report", id, 1, value, "report");

            IGameFlowProgress service = (IGameFlowProgress)progress;
            Assert.That(service.GetDisplaySnapshot().OverallProgress, Is.EqualTo(value));
            Assert.That(service.GetSnapshot().OverallProgress, Is.EqualTo(value));
        }

        [Test]
        public void WeightedProgress_ZeroWeightsRetainTerminalPolicy()
        {
            object progress = CreateTelemetry("GameFlowProgress");
            int first = (int)Invoke(progress, "Register", "Phase", "First", 0f);
            int second = (int)Invoke(progress, "Register", "Phase", "Second", 0f);
            IGameFlowProgress service = (IGameFlowProgress)progress;
            Invoke(progress, "BeginRun");
            Invoke(progress, "Begin", first, 1);
            Invoke(progress, "Skip", first);
            Assert.That(service.GetDisplaySnapshot().OverallProgress, Is.Zero);
            Invoke(progress, "Fail", second, "failed");
            Assert.That(service.GetSnapshot().OverallProgress, Is.EqualTo(1f));
            Assert.That(service.GetSnapshot().Entries[1].State, Is.EqualTo(GameFlowProgressState.Failed));
        }

        [Test]
        public void Changed_MulticastIsolatesFailuresAndRemovesLastMatchingSequence()
        {
            object progress = CreateTelemetry("GameFlowProgress");
            IGameFlowProgress service = (IGameFlowProgress)progress;
            int calls = 0;
            Action failing = () => throw new InvalidOperationException("multicast failure");
            Action healthy = () => calls++;
            Action combined = failing + healthy;

            service.Changed += combined;
            service.Changed += combined;
            service.Changed -= combined;
            LogAssert.Expect(LogType.Exception, new Regex("multicast failure", RegexOptions.Singleline));
            Invoke(progress, "BeginRun");
            Assert.That(calls, Is.EqualTo(1));

            service.Changed -= failing;
            Invoke(progress, "BeginRun");
            Assert.That(calls, Is.EqualTo(2));

            service.Changed -= healthy;
            Invoke(progress, "BeginRun");
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void Changed_ReentrantSnapshotAndUnsubscribePreserveCurrentNotification()
        {
            object progress = CreateTelemetry("GameFlowProgress");
            IGameFlowProgress service = (IGameFlowProgress)progress;
            int calls = 0;
            Action listener = null;
            listener = () =>
            {
                service.GetSnapshot();
                calls++;
                service.Changed -= listener;
            };
            service.Changed += listener;
            Invoke(progress, "BeginRun");
            Invoke(progress, "BeginRun");
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Diagnostics_WhenExceptionFormattingThrows_RecordsTerminalFailure()
        {
            object diagnostics = CreateTelemetry("GameFlowDiagnostics");
            IGameFlowDiagnostics service = (IGameFlowDiagnostics)diagnostics;
            Invoke(diagnostics, "BeginRun");
            long sequence = (long)Invoke(diagnostics, "BeginStep", "Phase", "Step", 1, 1);
            Exception failure = new UnformattableException();
            Invoke(diagnostics, "CompleteStep", sequence, GameFlowStepState.Failed, "abort", failure);
            GameFlowStepDiagnostic first = service.GetSnapshot().Steps[0];
            Invoke(diagnostics, "CompleteRun", GameFlowRunState.Failed, failure);
            GameFlowDiagnosticsSnapshot snapshot = service.GetSnapshot();

            Assert.That(snapshot.State, Is.EqualTo(GameFlowRunState.Failed));
            Assert.That(snapshot.Error, Does.Contain(nameof(UnformattableException)));
            Assert.That(snapshot.Steps[0], Is.SameAs(first));
            Assert.That(first.State, Is.EqualTo(GameFlowStepState.Failed));
            Assert.That(first.Error, Does.Contain(nameof(UnformattableException)));
        }

        [Test]
        public async Task RunAsync_WhenExceptionFormattingThrows_RecordsOriginalFailureAndWarning()
        {
            Exception failure = new UnformattableException();
            ContextStep step = CreateAsset<ContextStep>();
            step.name = "Unformattable";
            step.Execute = (_, __) => throw failure;
            LogAssert.Expect(
                LogType.Warning,
                new Regex(
                    "Game flow phase 'Startup', step 'Unformattable'.*action: abort",
                    RegexOptions.Singleline));

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = await ExpectAsync<GameFlowStepException>(flow.RunAsync().AsTask());
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();

                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(flow.IsCompleted, Is.False);
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[0].Error, Does.Contain(nameof(UnformattableException)));
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
            }
        }

        // Awaits the task instead of blocking the main thread, which its continuation may need.
        private static async Task<TException> ExpectAsync<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException exception)
            {
                return exception;
            }

            Assert.Fail("Expected " + typeof(TException).Name);
            return null;
        }

        private static async Task WaitForAsync(Func<bool> condition)
        {
            for (int frame = 0; frame < 200 && !condition(); frame++)
            {
                await Task.Yield();
            }
        }

        private static object CreateTelemetry(string typeName)
        {
            Type type = typeof(IGameFlowDiagnostics).Assembly.GetType("UnityArchitect.GameFlow." + typeName);
            Assert.That(type, Is.Not.Null);
            return Activator.CreateInstance(type, true);
        }

        private sealed class UnformattableException : Exception
        {
            public override string Message => throw new InvalidOperationException("message unavailable");
            public override string ToString() => throw new InvalidOperationException("format unavailable");
        }

        [Test]
        public void PerformanceSnapshot_WhenTargetIs30Fps_CountsAgainstThatBudget()
        {
            Type diagnosticsType = typeof(IGameFlowDiagnostics)
                .Assembly
                .GetType("UnityArchitect.GameFlow.GameFlowDiagnostics");
            object diagnostics = Activator.CreateInstance(diagnosticsType, true);

            Invoke(diagnostics, "BeginRun");
            Invoke(diagnostics, "SetTargetFrameRate", 30d);
            Invoke(diagnostics, "RecordPerformanceFrame", true, 20000000L, false, 0L);
            Invoke(diagnostics, "RecordPerformanceFrame", true, 40000000L, false, 0L);
            Invoke(diagnostics, "RecordPerformanceFrame", true, 70000000L, false, 0L);

            GameFlowPerformanceSnapshot performance = ((IGameFlowDiagnostics)diagnostics)
                    .GetSnapshot()
                    .Performance;

            Assert.That(performance.TargetFrameMilliseconds, Is.EqualTo(33.333333d).Within(0.000001d));
            Assert.That(performance.FramesOverTargetBudget, Is.EqualTo(2));
            Assert.That(performance.FramesOverHitchBudget, Is.EqualTo(1));
        }

        private static object Invoke(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);

            Assert.That(
                method,
                Is.Not.Null,
                $"Expected runtime method '{methodName}'.");
            return method.Invoke(target, arguments);
        }

        private sealed class ContextStep : GameFlowStep
        {
            public Func<GameFlowContext, CancellationToken, UniTask> Execute { get; set; }
            public int ExecutionCount { get; private set; }

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ExecutionCount++;
                return Execute(context, cancellationToken);
            }
        }

        private sealed class CallbackFailureHandler : IGameFlowFailureHandler
        {
            public Action OnFailure { get; set; }
            public int CallCount { get; private set; }

            public UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default)
            {
                CallCount++;
                OnFailure?.Invoke();
                return UniTask.CompletedTask;
            }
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

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IGameFlowProgress progress = context.GetRequiredService<IGameFlowProgress>();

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
            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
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

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IGameFlowProgress progress = context.GetRequiredService<IGameFlowProgress>();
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
                        context.ReportProgress(invalidValues[index], "Invalid");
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
