using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Firebase.Tests
{
    public sealed class FirebaseRuntimeTests
    {
        [SetUp]
        public void SetUp() => FirebaseRuntime.ResetForTests();

        [TearDown]
        public void TearDown() => FirebaseRuntime.ResetForTests();

        [Test]
        public async Task ConcurrentCallers_ShareOneInitialization()
        {
            int calls = 0;
            var gate = new TaskCompletionSource<bool>();
            FirebaseRuntime.OwnedInitializer = () =>
            {
                calls++;
                return gate.Task;
            };

            Task first = FirebaseRuntime.InitializeAsync();
            Task second = FirebaseRuntime.InitializeAsync();
            Assert.That(FirebaseRuntime.IsInitialized, Is.False);

            gate.SetResult(true);
            await first;
            await second;

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(FirebaseRuntime.IsInitialized, Is.True);
        }

        [Test]
        public async Task AfterInitialization_LaterCallsDoNotRunInitializerAgain()
        {
            int calls = 0;
            FirebaseRuntime.OwnedInitializer = () =>
            {
                calls++;
                return Task.CompletedTask;
            };

            await FirebaseRuntime.InitializeAsync();
            await FirebaseRuntime.InitializeAsync();

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public async Task FailedAttempt_ReachesEveryCaller_AndCanBeRetried()
        {
            int calls = 0;
            var gate = new TaskCompletionSource<bool>();
            FirebaseRuntime.OwnedInitializer = async () =>
            {
                calls++;
                await gate.Task;
                throw new InvalidOperationException("dependencies missing");
            };

            Task first = FirebaseRuntime.InitializeAsync();
            Task second = FirebaseRuntime.InitializeAsync();
            gate.SetResult(true);

            Assert.That(await CaptureAsync(first), Is.InstanceOf<InvalidOperationException>());
            Assert.That(await CaptureAsync(second), Is.InstanceOf<InvalidOperationException>());
            Assert.That(FirebaseRuntime.IsInitialized, Is.False);

            FirebaseRuntime.OwnedInitializer = () =>
            {
                calls++;
                return Task.CompletedTask;
            };
            await FirebaseRuntime.InitializeAsync();

            Assert.That(calls, Is.EqualTo(2));
            Assert.That(FirebaseRuntime.IsInitialized, Is.True);
        }

        [Test]
        public async Task CancelledCaller_DoesNotCancelTheSharedInitialization()
        {
            var gate = new TaskCompletionSource<bool>();
            FirebaseRuntime.OwnedInitializer = () => gate.Task;
            using var cancellation = new CancellationTokenSource();

            Task cancelled = FirebaseRuntime.InitializeAsync(cancellation.Token);
            cancellation.Cancel();

            Assert.That(await CaptureAsync(cancelled), Is.InstanceOf<OperationCanceledException>());
            Assert.That(FirebaseRuntime.IsInitialized, Is.False);

            gate.SetResult(true);
            await FirebaseRuntime.InitializeAsync();

            Assert.That(FirebaseRuntime.IsInitialized, Is.True);
        }

        [Test]
        public async Task AlreadyCancelledToken_ThrowsBeforeStartingInitialization()
        {
            int calls = 0;
            FirebaseRuntime.OwnedInitializer = () =>
            {
                calls++;
                return Task.CompletedTask;
            };

            Exception error = await CaptureAsync(FirebaseRuntime.InitializeAsync(new CancellationToken(true)));

            Assert.That(error, Is.InstanceOf<OperationCanceledException>());
            Assert.That(calls, Is.Zero);
        }

        private static async Task<Exception> CaptureAsync(Task task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }
    }
}
