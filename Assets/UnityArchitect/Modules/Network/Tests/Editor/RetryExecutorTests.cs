using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class RetryExecutorTests
    {
        private IApplication _application;
        private IRetryExecutor _retry;

        [SetUp]
        public void SetUp()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new NetworkModule());
            _application = builder.Build();
            _retry = _application.Services.GetRequiredService<IRetryExecutor>();
        }

        [TearDown]
        public void TearDown()
        {
            _application.Dispose();
        }

        [Test]
        public async Task ExecuteAsync_WhenFirstAttemptSucceeds_RunsOnce()
        {
            int attempts = 0;

            await _retry.ExecuteAsync(
                _ =>
                {
                    attempts++;
                    return Task.CompletedTask;
                },
                RetryOptions.NoRetry);

            Assert.That(attempts, Is.EqualTo(1));
        }

        [Test]
        public void ExecuteAsync_WhenEveryAttemptFails_RethrowsLastFailureAfterMaximumAttempts()
        {
            int attempts = 0;

            InvalidOperationException failure = Assert.ThrowsAsync<InvalidOperationException>(
                () => _retry.ExecuteAsync(
                    _ => Task.FromException<int>(new InvalidOperationException("attempt " + ++attempts)),
                    new RetryOptions(3, TimeSpan.Zero, shouldRetry: (_, __) => true)));

            Assert.That(attempts, Is.EqualTo(3));
            Assert.That(failure.Message, Is.EqualTo("attempt 3"));
        }

        [Test]
        public void ExecuteAsync_WhenClassifierRejectsFailure_DoesNotRetry()
        {
            int attempts = 0;

            Assert.ThrowsAsync<InvalidOperationException>(
                () => _retry.ExecuteAsync(
                    _ =>
                    {
                        attempts++;
                        return Task.FromException(new InvalidOperationException("permanent"));
                    },
                    new RetryOptions(5, TimeSpan.Zero, shouldRetry: (_, __) => false)));

            Assert.That(attempts, Is.EqualTo(1));
        }

        [Test]
        public void ExecuteAsync_WhenClassifierIsGivenAttemptNumber_StopsRetryingAtMaximum()
        {
            var seenAttempts = new System.Collections.Generic.List<int>();

            Assert.ThrowsAsync<InvalidOperationException>(
                () => _retry.ExecuteAsync(
                    _ => Task.FromException(new InvalidOperationException("transient")),
                    new RetryOptions(
                        3,
                        TimeSpan.Zero,
                        shouldRetry: (_, attempt) =>
                        {
                            seenAttempts.Add(attempt);
                            return true;
                        })));

            Assert.That(seenAttempts, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void ExecuteAsync_WhenCallerCancels_DoesNotRetry()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                int attempts = 0;

                Assert.CatchAsync<OperationCanceledException>(
                    () => _retry.ExecuteAsync(
                        token =>
                        {
                            attempts++;
                            cancellation.Cancel();
                            token.ThrowIfCancellationRequested();
                            return Task.CompletedTask;
                        },
                        new RetryOptions(5, TimeSpan.Zero, shouldRetry: (_, __) => true),
                        cancellation.Token));

                Assert.That(attempts, Is.EqualTo(1));
            }
        }

        [Test]
        public void ExecuteAsync_WhenOptionsAreDefault_Throws()
        {
            Assert.ThrowsAsync<ArgumentException>(
                () => _retry.ExecuteAsync(_ => Task.CompletedTask, default(RetryOptions)));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void RetryOptions_WhenMaximumAttemptsIsNotPositive_Throws(int attempts)
        {
            Assert.That(() => new RetryOptions(attempts, TimeSpan.Zero), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void RetryOptions_WhenBackoffMultiplierIsBelowOne_Throws()
        {
            Assert.That(
                () => new RetryOptions(1, TimeSpan.Zero, backoffMultiplier: 0.5d),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void RetryOptions_WhenMaximumDelayIsBelowInitialDelay_Throws()
        {
            Assert.That(
                () => new RetryOptions(1, TimeSpan.FromSeconds(2), maximumDelay: TimeSpan.FromSeconds(1)),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [TestCase(-0.1d)]
        [TestCase(1.1d)]
        [TestCase(double.NaN)]
        public void RetryOptions_WhenJitterFactorIsOutOfRange_Throws(double jitter)
        {
            Assert.That(
                () => new RetryOptions(1, TimeSpan.Zero, jitterFactor: jitter),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }
}
