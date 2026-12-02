using System;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Scheduling.Tests
{
    [TestFixture]
    public sealed class UnitySchedulerTests
    {
        private IApplication _application;
        private IScheduler _scheduler;
        private ControlledLifecycle _lifecycle;
        private ControlledClock _clock;
        private RecordingLog _log;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_lifecycle != null)
            {
                Assert.That(_lifecycle.ListenerCount, Is.Zero);
            }
        }

        [Test]
        public void Dependencies_AreNotExposedAsMutableArray()
        {
            Assert.That(new UnitySchedulerModule().Dependencies, Is.Not.InstanceOf<Type[]>());
        }

        [Test]
        public void Schedule_WhenScaledTimePaused_UnscaledWorkStillCompletes()
        {
            Create();
            int scaled = 0;
            int unscaled = 0;
            IScheduledTask scaledTask = _scheduler.Schedule(
                TimeSpan.FromSeconds(1), () => scaled++, ScheduleTimeMode.Scaled);
            IScheduledTask unscaledTask = _scheduler.Schedule(TimeSpan.FromSeconds(1), () => unscaled++);
            Tick(0f, 1f);
            Assert.That(scaled, Is.Zero);
            Assert.That(unscaled, Is.EqualTo(1));
            Assert.That(unscaledTask.IsActive, Is.False);
            Tick(1f, 0f);
            Assert.That(scaled, Is.EqualTo(1));
            Assert.That(scaledTask.IsActive, Is.False);
            Assert.That(_scheduler.ScheduledCount, Is.Zero);
        }

        [Test]
        public void ScheduleRepeating_WhenLargeDelta_CoalescesAndHandleCancels()
        {
            Create();
            int calls = 0;
            IScheduledTask task = _scheduler.ScheduleRepeating(TimeSpan.Zero, TimeSpan.FromSeconds(1), () => calls++);
            Tick(0f, 10f);
            Assert.That(calls, Is.EqualTo(1));
            Tick(0f, 0f);
            Assert.That(calls, Is.EqualTo(1));
            Tick(0f, 1f);
            Assert.That(calls, Is.EqualTo(2));
            task.Dispose();
            task.Dispose();
            Tick(0f, 10f);
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(task.IsActive, Is.False);
            Assert.That(_scheduler.ScheduledCount, Is.Zero);
        }

        [Test]
        public void Tick_WhenBothQueuesBacklogged_AlternatesWithinConfiguredBudget()
        {
            Create(1);
            int scaled = 0;
            int unscaled = 0;
            _scheduler.ScheduleRepeating(TimeSpan.Zero, TimeSpan.FromSeconds(1),
                () => scaled++, ScheduleTimeMode.Scaled);
            _scheduler.ScheduleRepeating(TimeSpan.Zero, TimeSpan.FromSeconds(1), () => unscaled++);
            Tick(1f, 1f);
            Assert.That(scaled + unscaled, Is.EqualTo(1));
            Tick(1f, 1f);
            Assert.That(scaled, Is.EqualTo(1));
            Assert.That(unscaled, Is.EqualTo(1));
        }

        [TestCase(ScheduledCallbackFailurePolicy.CancelTask, 1, false)]
        [TestCase(ScheduledCallbackFailurePolicy.Continue, 2, true)]
        public void ScheduleRepeating_WhenCallbackFails_HonorsPolicy(
            ScheduledCallbackFailurePolicy policy, int expectedCalls, bool expectedActive)
        {
            Create();
            int calls = 0;
            IScheduledTask task = _scheduler.ScheduleRepeating(
                TimeSpan.Zero, TimeSpan.FromSeconds(1), () =>
                {
                    calls++;
                    throw new InvalidOperationException("controlled callback");
                }, failurePolicy: policy);
            Tick(0f, 1f);
            Tick(0f, 1f);
            Assert.That(calls, Is.EqualTo(expectedCalls));
            Assert.That(task.IsActive, Is.EqualTo(expectedActive));
            Assert.That(_log.ErrorCount, Is.EqualTo(expectedCalls));
        }

        [Test]
        public void Tick_WhenFirstCallbackCancelsCollectedSecond_PreventsSecondInvocation()
        {
            Create();
            int calls = 0;
            IScheduledTask second = null;
            _scheduler.Schedule(TimeSpan.Zero, () => second.Dispose());
            second = _scheduler.Schedule(TimeSpan.Zero, () => calls++);
            Tick(0f, 1f);
            Assert.That(calls, Is.Zero);
            Assert.That(second.IsActive, Is.False);
        }

        [Test]
        public void Dispose_WhenCalledFromCallback_InvalidatesRemainingDueWork()
        {
            Create();
            int calls = 0;
            _scheduler.Schedule(TimeSpan.Zero, () => _application.Dispose());
            IScheduledTask task = _scheduler.Schedule(TimeSpan.Zero, () => calls++);
            Tick(0f, 1f);
            Assert.That(calls, Is.Zero);
            Assert.That(task.IsActive, Is.False);
            _application.Dispose();
            Assert.Throws<ObjectDisposedException>(() => _scheduler.Schedule(TimeSpan.Zero, () => { }));
        }

        [Test]
        public void Schedule_WhenInputInvalid_RejectsWithoutQueueMutation()
        {
            Create();
            Assert.Throws<ArgumentOutOfRangeException>(() => new SchedulerOptions(0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _scheduler.Schedule(TimeSpan.FromSeconds(-1), () => { }));
            Assert.Throws<ArgumentNullException>(() => _scheduler.Schedule(TimeSpan.Zero, null));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _scheduler.Schedule(TimeSpan.Zero, () => { }, (ScheduleTimeMode)99));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _scheduler.ScheduleRepeating(TimeSpan.Zero, TimeSpan.Zero, () => { }));
            Assert.Throws<ArgumentOutOfRangeException>(() => _scheduler.ScheduleRepeating(
                TimeSpan.Zero, TimeSpan.FromSeconds(1), () => { },
                failurePolicy: (ScheduledCallbackFailurePolicy)99));
            Assert.That(_scheduler.ScheduledCount, Is.Zero);
        }

        private void Create(int budget = SchedulerOptions.DefaultMaxCallbacksPerUpdate)
        {
            _lifecycle = new ControlledLifecycle();
            _clock = new ControlledClock();
            _log = new RecordingLog();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IUnityLifecycle>(_lifecycle);
            builder.Services.AddSingleton<IGameClock>(_clock);
            builder.Services.AddSingleton<ILogService>(_log);
            new UnitySchedulerModule(new SchedulerOptions(budget)).ConfigureServices(builder.Services);
            _application = builder.Build();
            _scheduler = _application.Services.GetRequiredService<IScheduler>();
        }

        private void Tick(float scaled, float unscaled)
        {
            _clock.DeltaTime = scaled;
            _clock.UnscaledDeltaTime = unscaled;
            _lifecycle.RaiseUpdate();
        }

        private sealed class ControlledLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated;
            public int ListenerCount => Updated?.GetInvocationList().Length ?? 0;
            public event Action LateUpdated
            {
                add
                {
                }
                remove
                {
                }
            }
            public event Action FixedUpdated
            {
                add
                {
                }
                remove
                {
                }
            }
            public event Action<bool> FocusChanged
            {
                add
                {
                }
                remove
                {
                }
            }
            public event Action<bool> PauseChanged
            {
                add
                {
                }
                remove
                {
                }
            }
            public event Action LowMemory
            {
                add
                {
                }
                remove
                {
                }
            }
            public event Action Quitting
            {
                add
                {
                }
                remove
                {
                }
            }
            public void RaiseUpdate() => Updated?.Invoke();
        }

        private sealed class ControlledClock : IGameClock
        {
            public float DeltaTime { get; set; }
            public float UnscaledDeltaTime { get; set; }
            public float FixedDeltaTime => 0f;
            public float TimeScale => 1f;
            public float DesiredTimeScale => 1f;
            public bool IsPaused => DeltaTime == 0f;
            public event Action<float> TimeScaleChanged
            {
                add
                {
                }
                remove
                {
                }
            }
            public void SetTimeScale(float value) => throw new NotSupportedException("Controlled delta fixture.");
            public IGamePauseHandle AcquirePause() => throw new NotSupportedException("Controlled delta fixture.");
        }

        private sealed class RecordingLog : ILogService
        {
            public int ErrorCount;
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message)
            {
            }
            public void Log(LogLevel level, string message, Exception exception)
            {
                if (level == LogLevel.Error)
                {
                    ErrorCount++;
                }
            }
        }
    }
}
