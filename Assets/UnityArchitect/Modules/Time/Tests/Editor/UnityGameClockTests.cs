using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Async;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Time;
using UnityTime = UnityEngine.Time;

namespace UnityArchitect.Platforms.Unity.Time.Tests
{
    [TestFixture]
    public sealed class UnityGameClockTests
    {
        private IApplication _application;
        private IGameClock _clock;
        private ControlledLifecycle _lifecycle;
        private float _entryScale;
        private float _entryFixedDelta;

        [SetUp]
        public void SetUp()
        {
            _entryScale = UnityTime.timeScale;
            _entryFixedDelta = UnityTime.fixedDeltaTime;
            UnityTime.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                _application?.Dispose();
                if (_lifecycle != null)
                {
                    Assert.That(_lifecycle.ListenerCount, Is.Zero);
                }
            }
            finally
            {
                UnityTime.timeScale = _entryScale;
                UnityTime.fixedDeltaTime = _entryFixedDelta;
            }
        }

        [Test]
        public void AcquirePause_WhenMultipleOwners_ResumesOnlyAfterLastRelease()
        {
            Create();
            IGamePauseHandle first = _clock.AcquirePause();
            IGamePauseHandle second = _clock.AcquirePause();
            _clock.SetTimeScale(2f);
            Assert.That(_clock.TimeScale, Is.Zero);
            Assert.That(_clock.DesiredTimeScale, Is.EqualTo(2f));
            first.Dispose();
            first.Dispose();
            Assert.That(_clock.IsPaused, Is.True);
            Assert.That(first.IsActive, Is.False);
            Assert.That(second.IsActive, Is.True);
            second.Dispose();
            Assert.That(_clock.TimeScale, Is.EqualTo(2f));
            Assert.That(UnityTime.fixedDeltaTime, Is.EqualTo(_entryFixedDelta));
        }

        [Test]
        public void AcquirePause_WhenExternallyPaused_PreservesExternalOwner()
        {
            UnityTime.timeScale = 0f;
            Create();
            IGamePauseHandle pause = _clock.AcquirePause();
            pause.Dispose();
            Assert.That(_clock.TimeScale, Is.Zero);
            UnityTime.timeScale = 0.5f;
            _lifecycle.RaiseUpdate();
            Assert.That(_clock.DesiredTimeScale, Is.EqualTo(0.5f));
            Assert.That(_clock.IsPaused, Is.False);
        }

        [Test]
        public void ObserveTimeScale_WhenExternalPositiveChangeDuringPause_ReappliesOwnedPause()
        {
            Create();
            IGamePauseHandle pause = _clock.AcquirePause();
            UnityTime.timeScale = 3f;
            _lifecycle.RaiseUpdate();
            Assert.That(_clock.TimeScale, Is.Zero);
            Assert.That(_clock.DesiredTimeScale, Is.EqualTo(3f));
            pause.Dispose();
            Assert.That(_clock.TimeScale, Is.EqualTo(3f));
        }

        [Test]
        public void SetTimeScale_WhenUnchanged_DoesNotRepeatNotification()
        {
            Create();
            int notifications = 0;
            _clock.TimeScaleChanged += value => notifications++;
            _clock.SetTimeScale(2f);
            _clock.SetTimeScale(2f);
            _lifecycle.RaiseUpdate();
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(_clock.DeltaTime, Is.EqualTo(UnityTime.deltaTime));
            Assert.That(_clock.UnscaledDeltaTime, Is.EqualTo(UnityTime.unscaledDeltaTime));
            Assert.That(_clock.FixedDeltaTime, Is.EqualTo(UnityTime.fixedDeltaTime));
        }

        [Test]
        public void TimeScaleChanged_WhenSubscriberThrows_NotifiesOtherSubscribers()
        {
            Create();
            float observed = 0f;
            _clock.TimeScaleChanged += value => throw new InvalidOperationException("controlled subscriber");
            _clock.TimeScaleChanged += value => observed = value;
            Exception reported = null;
            Action<Exception> previous = SafeEventInvoker.DefaultErrorReporter;
            SafeEventInvoker.DefaultErrorReporter = exception => reported = exception;
            try
            {
                _clock.SetTimeScale(2f);
            }
            finally
            {
                SafeEventInvoker.DefaultErrorReporter = previous;
            }

            Assert.That(observed, Is.EqualTo(2f));
            Assert.That(reported, Is.InstanceOf<InvalidOperationException>());
            Assert.That(reported.Message, Does.Contain("controlled subscriber"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void SetTimeScale_WhenInvalid_RejectsWithoutMutation(float value)
        {
            Create();
            Assert.Throws<ArgumentOutOfRangeException>(() => _clock.SetTimeScale(value));
            Assert.That(_clock.TimeScale, Is.EqualTo(1f));
            Assert.That(_clock.DesiredTimeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Dispose_WhenOwnsCurrentScale_RestoresEntryAndDeactivatesPause()
        {
            Create();
            IGamePauseHandle pause = _clock.AcquirePause();
            _application.Dispose();
            _application.Dispose();
            pause.Dispose();
            Assert.That(pause.IsActive, Is.False);
            Assert.That(UnityTime.timeScale, Is.EqualTo(1f));
            Assert.That(_lifecycle.ListenerCount, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => _clock.AcquirePause());
        }

        [Test]
        public void Dispose_WhenExternalScaleChanged_PreservesExternalValue()
        {
            Create();
            _clock.SetTimeScale(2f);
            UnityTime.timeScale = 0.5f;
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.EqualTo(0.5f));
        }

        [Test]
        public void Dispose_WhenExternalScaleWasPausedAndResumed_PreservesExternalValue()
        {
            Create();
            UnityTime.timeScale = 2f;
            _clock.AcquirePause().Dispose();
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.EqualTo(2f));
        }

        [Test]
        public void Dispose_WhenExternalOwnerResumedEntryPause_DoesNotFreezeGame()
        {
            UnityTime.timeScale = 0f;
            Create();
            UnityTime.timeScale = 1f;
            _clock.AcquirePause().Dispose();
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Dispose_WhenClockOverrodeExternalPause_DoesNotRestoreThePause()
        {
            Create();
            UnityTime.timeScale = 0f;
            _lifecycle.RaiseUpdate();
            _clock.SetTimeScale(2f);
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Dispose_WhenExternalPauseIsCurrent_PreservesPause()
        {
            Create();
            UnityTime.timeScale = 0f;
            _lifecycle.RaiseUpdate();
            _clock.AcquirePause();
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.Zero);
        }

        [Test]
        public void Dispose_WhenExternalScaleChangedDuringOwnedPause_RestoresExternalValue()
        {
            Create();
            _clock.AcquirePause();
            UnityTime.timeScale = 3f;
            _lifecycle.RaiseUpdate();
            _application.Dispose();
            Assert.That(UnityTime.timeScale, Is.EqualTo(3f));
        }

        [Test]
        public void TimeScaleChanged_WhenSubscriberChangesScale_LaterSubscriberEndsWithNewestValue()
        {
            Create();
            var observed = new List<float>();
            _clock.TimeScaleChanged += value =>
            {
                if (value == 2f)
                {
                    _clock.SetTimeScale(3f);
                }
            };
            _clock.TimeScaleChanged += value => observed.Add(value);
            _clock.SetTimeScale(2f);
            Assert.That(observed, Is.EqualTo(new[] { 3f }));
        }

        [Test]
        public void Dependencies_AreNotExposedAsMutableArray()
        {
            Assert.That(new UnityTimeModule().Dependencies, Is.Not.InstanceOf<Type[]>());
        }

        [UnityTest]
        public IEnumerator SetTimeScale_WhenCalledFromWorker_RejectsBeforeUnityMutation()
        {
            Create();
            Task<Exception> operation = Task.Run(() =>
            {
                try
                {
                    _clock.SetTimeScale(2f);
                    return null;
                }
                catch (Exception exception)
                {
                    return exception;
                }
            });
            float deadline = UnityTime.realtimeSinceStartup + 5f;
            while (!operation.IsCompleted && UnityTime.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(operation.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(operation.GetAwaiter().GetResult(), Is.TypeOf<InvalidOperationException>());
            Assert.That(UnityTime.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void SystemClock_WhenResolved_SeparatesWallAndMonotonicObservations()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            new TimeModule().ConfigureServices(builder.Services);
            _application = builder.Build();
            IClock clock = _application.Services.GetRequiredService<IClock>();
            DateTimeOffset before = DateTimeOffset.UtcNow;
            DateTimeOffset observed = clock.UtcNow;
            long unix = clock.UnixTimeMilliseconds;
            DateTimeOffset after = DateTimeOffset.UtcNow;
            Assert.That(observed, Is.InRange(before, after));
            Assert.That(unix, Is.InRange(before.ToUnixTimeMilliseconds(), after.ToUnixTimeMilliseconds()));
            TimeSpan first = clock.Elapsed;
            TimeSpan second = clock.Elapsed;
            Assert.That(first, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
            Assert.That(second, Is.GreaterThanOrEqualTo(first));
        }

        private void Create()
        {
            _lifecycle = new ControlledLifecycle();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IUnityLifecycle>(_lifecycle);
            new UnityTimeModule().ConfigureServices(builder.Services);
            _application = builder.Build();
            _clock = _application.Services.GetRequiredService<IGameClock>();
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
    }
}
