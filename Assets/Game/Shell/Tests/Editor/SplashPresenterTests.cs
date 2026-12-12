using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Splash;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.Tests
{
    [Timeout(10000)]
    public sealed class SplashPresenterTests
    {
        private SplashConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SplashConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        [TestCase(1f)]
        public void SplashConfig_WhenDurationRepresentable_ValidatesAndConverts(float seconds)
        {
            SetMinimumDuration(seconds);
            Assert.DoesNotThrow(_config.Validate);
            Assert.That(_config.GetValidatedMinimumDisplayDuration(), Is.EqualTo(TimeSpan.FromSeconds(seconds)));
            Assert.That(_config.MinimumDisplayDuration, Is.EqualTo(seconds));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        [TestCase(float.Epsilon)]
        [TestCase(float.MaxValue)]
        public void SplashConfig_WhenDurationInvalid_RejectsValue(float seconds)
        {
            SetMinimumDuration(seconds);
            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(_config.Validate);
            if (seconds == float.MaxValue)
            {
                Assert.That(actual.InnerException, Is.TypeOf<OverflowException>());
                Assert.That(actual.Message, Does.Contain("TimeSpan"));
            }
            else if (seconds == float.Epsilon)
            {
                Assert.That(actual.Message, Does.Contain("TimeSpan"));
            }
            else
            {
                Assert.That(actual.Message, Does.Contain("finite, non-negative"));
            }
        }

        [Test]
        public async Task PlayExit_WhenNoEnterCommitted_DoesNotWaitForMinimumDuration()
        {
            using (var fixture = new SplashAnimationSettlementTests.ViewFixture())
            {
                SetMinimumDuration(60f);
                SplashPresenter presenter = new SplashPresenter(fixture.View, new RecordingHost(), _config);
                presenter.Initialize();
                try
                {
                    fixture.View.Show();
                    Task exit = presenter.PlayExitAsync().AsTask();
                    Assert.That(exit.IsCompleted, Is.True);
                    await exit;
                    fixture.AssertVisualState(false);
                    Assert.That(ReadTimestamp(presenter), Is.Null);
                }
                finally
                {
                    presenter.Dispose();
                }
            }
        }

        [Test]
        public async Task PlayExit_WhenMinimumDurationPendingAndCancelled_PreservesCommittedEnter()
        {
            using (var fixture = new SplashAnimationSettlementTests.ViewFixture())
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                SetMinimumDuration(60f);
                SplashPresenter presenter = new SplashPresenter(fixture.View, new RecordingHost(), _config);
                presenter.Initialize();
                Task exit = null;
                try
                {
                    await presenter.PlayEnterAsync().AsTask();
                    long? timestamp = ReadTimestamp(presenter);
                    Assert.That(timestamp.HasValue, Is.True);
                    exit = presenter.PlayExitAsync(source.Token).AsTask();
                    Assert.That(exit.IsCompleted, Is.False);
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => exit);
                    Assert.That(ReadTimestamp(presenter), Is.EqualTo(timestamp));
                    fixture.AssertVisualState(true);
                }
                finally
                {
                    source.Cancel();
                    if (exit != null)
                    {
                        try
                        {
                            await exit;
                        }
                        catch (Exception)
                        {
                            // Assertions own the expected outcome; cleanup awaits settlement.
                        }
                    }

                    presenter.Dispose();
                }
            }
        }

        [Test]
        public async Task PlayExit_WhenMinimumDurationElapsed_CommitsHideAndClearsTiming()
        {
            using (var fixture = new SplashAnimationSettlementTests.ViewFixture())
            {
                SetMinimumDuration(1f);
                SplashPresenter presenter = new SplashPresenter(fixture.View, new RecordingHost(), _config);
                presenter.Initialize();
                try
                {
                    await presenter.PlayEnterAsync().AsTask();
                    TimestampField().SetValue(presenter, (long?)(Stopwatch.GetTimestamp() - 2L * Stopwatch.Frequency));
                    Task exit = presenter.PlayExitAsync().AsTask();
                    Assert.That(exit.IsCompleted, Is.True);
                    await exit;
                    Assert.That(ReadTimestamp(presenter), Is.Null);
                    fixture.AssertVisualState(false);
                }
                finally
                {
                    presenter.Dispose();
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Dispose_DuringSplashAnimation_PreventsStaleRecovery(bool entering)
        {
            using (var fixture = new SplashAnimationSettlementTests.ViewFixture())
            {
                SetMinimumDuration(0f);
                SplashPresenter presenter = new SplashPresenter(fixture.View, new RecordingHost(), _config);
                presenter.Initialize();
                Task animation = null;
                try
                {
                    if (!entering)
                    {
                        await presenter.PlayEnterAsync().AsTask();
                    }

                    fixture.SetFloat(entering ? "backgroundEnterDuration" : "backgroundExitDuration", 60f);
                    animation = (entering ? presenter.PlayEnterAsync() : presenter.PlayExitAsync()).AsTask();
                    Assert.That(animation.IsCompleted, Is.False);
                    presenter.Dispose();
                    fixture.AssertVisualState(false);
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => animation);
                    fixture.AssertVisualState(false);
                    Assert.That(ReadTimestamp(presenter), Is.Null);
                    await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => presenter.PlayEnterAsync().AsTask());
                }
                finally
                {
                    presenter.Dispose();
                    await ObserveAnimationAsync(animation);
                }
            }
        }

        [Test]
        public async Task Dispose_DuringMinimumDuration_CancelsWaitAndClearsTiming()
        {
            using (var fixture = new SplashAnimationSettlementTests.ViewFixture())
            {
                SetMinimumDuration(60f);
                SplashPresenter presenter = new SplashPresenter(fixture.View, new RecordingHost(), _config);
                presenter.Initialize();
                Task animation = null;
                try
                {
                    await presenter.PlayEnterAsync().AsTask();
                    animation = presenter.PlayExitAsync().AsTask();
                    Assert.That(animation.IsCompleted, Is.False);
                    FieldInfo field = typeof(SplashPresenter).GetField("_lifetimeSource", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.That(field, Is.Not.Null);
                    CancellationTokenSource lifetime = (CancellationTokenSource)field.GetValue(presenter);

                    presenter.Dispose();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => animation);
                    Assert.That(() => { _ = lifetime.Token; }, Throws.TypeOf<ObjectDisposedException>());
                    Assert.That(ReadTimestamp(presenter), Is.Null);
                    fixture.AssertVisualState(false);
                    await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => presenter.PlayExitAsync().AsTask());
                }
                finally
                {
                    presenter.Dispose();
                    await ObserveAnimationAsync(animation);
                }
            }
        }

        private static async Task ObserveAnimationAsync(Task animation)
        {
            if (animation == null)
            {
                return;
            }

            try
            {
                await animation;
            }
            catch (Exception)
            {
            }
        }

        private void SetMinimumDuration(float seconds)
        {
            FieldInfo field = typeof(SplashConfig).GetField("minimumDisplayDuration", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(_config, seconds);
        }

        private static FieldInfo TimestampField()
        {
            FieldInfo field = typeof(SplashPresenter).GetField("_fullyVisibleAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return field;
        }

        private static long? ReadTimestamp(SplashPresenter presenter) => (long?)TimestampField().GetValue(presenter);

        private sealed class RecordingHost : ISplashFlowHost
        {
            public void Attach(ISplashPresentation presentation) { }
            public void Detach(ISplashPresentation presentation) { }
        }
    }
}
