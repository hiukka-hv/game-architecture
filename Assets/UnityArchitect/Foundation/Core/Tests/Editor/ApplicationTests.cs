using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Tests
{
    [Timeout(5000)]
    public sealed class ApplicationTests
    {
        [Test]
        public async Task Shutdown_InvokesHandlersInReverseRegistrationOrder()
        {
            List<string> calls = new List<string>();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new RecordingHandler("first", calls));
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new RecordingHandler("second", calls));

            using (IApplication application = builder.Build())
            {
                await application.ShutdownAsync();
                Assert.That(calls, Is.EqualTo(new[] { "second", "first" }));
            }
        }

        [Test]
        public async Task CallerCancellation_DoesNotCancelSharedShutdown()
        {
            BlockingHandler handler = new BlockingHandler();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                handler);
            IApplication application = builder.Build();

            try
            {
                using (CancellationTokenSource cancellation =
                       new CancellationTokenSource())
                {
                    Task callerWait = application.ShutdownAsync(
                        cancellation.Token);
                    await handler.Started;
                    cancellation.Cancel();

                    OperationCanceledException cancellationException = null;

                    try
                    {
                        await callerWait;
                    }
                    catch (OperationCanceledException exception)
                    {
                        cancellationException = exception;
                    }

                    Assert.That(cancellationException, Is.Not.Null);
                    Assert.That(
                        cancellationException.CancellationToken,
                        Is.EqualTo(cancellation.Token));
                }

                Assert.That(handler.ReceivedToken.CanBeCanceled, Is.False);
                handler.Complete();
                await application.ShutdownAsync();
                Assert.That(handler.InvocationCount, Is.EqualTo(1));
            }
            finally
            {
                handler.Complete();
                await application.ShutdownAsync();
                application.Dispose();
            }
        }

        [Test]
        public async Task Dispose_RejectsRunningShutdownAndSucceedsAfterCompletion()
        {
            BlockingHandler handler = new BlockingHandler();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                handler);
            IApplication application = builder.Build();
            Task shutdown = application.ShutdownAsync();

            try
            {
                await handler.Started;
                InvalidOperationException exception =
                    Assert.Throws<InvalidOperationException>(
                        () => application.Dispose());
                Assert.That(
                    exception.Message,
                    Does.Contain("shutdown is still running"));

                handler.Complete();
                await shutdown;
                Assert.DoesNotThrow(() => application.Dispose());
            }
            finally
            {
                handler.Complete();
                await shutdown;
                application.Dispose();
            }
        }

        [Test]
        public async Task Shutdown_WhenHandlersFail_ContinuesInReverseOrderAndAggregatesFailures()
        {
            List<string> calls = new List<string>();
            InvalidOperationException firstFailure =
                new InvalidOperationException("first failure");
            InvalidOperationException secondFailure =
                new InvalidOperationException("second failure");
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new FailingHandler("first", calls, firstFailure));
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new RecordingHandler("middle", calls));
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new FailingHandler("last", calls, secondFailure));
            IApplication application = builder.Build();

            try
            {
                AggregateException shutdownException = null;

                try
                {
                    await application.ShutdownAsync();
                }
                catch (AggregateException exception)
                {
                    shutdownException = exception;
                }

                Assert.That(
                    calls,
                    Is.EqualTo(new[] { "last", "middle", "first" }));
                Assert.That(shutdownException, Is.Not.Null);
                Assert.That(
                    shutdownException.InnerExceptions,
                    Is.EqualTo(new Exception[] { secondFailure, firstFailure }));
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task Shutdown_WhenCalledConcurrentlyOrRepeatedly_InvokesHandlersOnce()
        {
            BlockingHandler handler = new BlockingHandler();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                handler);
            IApplication application = builder.Build();
            Task firstCaller = null;
            Task secondCaller = null;

            try
            {
                firstCaller = application.ShutdownAsync();
                await handler.Started;
                secondCaller = application.ShutdownAsync();

                Assert.That(handler.InvocationCount, Is.EqualTo(1));

                handler.Complete();
                await Task.WhenAll(firstCaller, secondCaller);
                await application.ShutdownAsync();

                Assert.That(handler.InvocationCount, Is.EqualTo(1));
            }
            finally
            {
                handler.Complete();

                if (firstCaller != null)
                {
                    await firstCaller;
                }

                if (secondCaller != null)
                {
                    await secondCaller;
                }

                application.Dispose();
            }
        }

        [Test]
        public async Task Dispose_WhenShutdownFailed_ReleasesOwnedServices()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<DisposableService>();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new FailingHandler(
                    "failure",
                    new List<string>(),
                    new InvalidOperationException("shutdown failure")));
            IApplication application = builder.Build();
            DisposableService service =
                application.Services.GetRequiredService<DisposableService>();

            try
            {
                AggregateException shutdownException = null;

                try
                {
                    await application.ShutdownAsync();
                }
                catch (AggregateException exception)
                {
                    shutdownException = exception;
                }

                Assert.That(shutdownException, Is.Not.Null);
                Assert.That(service.IsDisposed, Is.False);

                application.Dispose();

                Assert.That(service.IsDisposed, Is.True);
            }
            finally
            {
                application.Dispose();
            }
        }
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public async Task Shutdown_WhenCleanupRemains_RetriesOnlyPendingAndPreservesTerminalFailure(
            bool terminalFailure,
            bool returnsWithoutFailure)
        {
            List<string> calls = new List<string>();
            RetryableHandler pending = new RetryableHandler
            {
                ReturnsWithoutFailure = returnsWithoutFailure
            };
            InvalidOperationException terminal = new InvalidOperationException("terminal");
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<DisposableService>();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new RecordingHandler("completed", calls));
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(pending);
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                new RecordingHandler("later", calls));
            if (terminalFailure)
            {
                builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(
                    new FailingHandler("terminal", calls, terminal));
            }

            IApplication application = builder.Build();
            DisposableService owned = application.Services.GetRequiredService<DisposableService>();
            IShutdownCleanupState state = (IShutdownCleanupState)application;
            try
            {
                AggregateException first = Assert.ThrowsAsync<AggregateException>(
                    async () => await application.ShutdownAsync());
                Assert.That(first, Is.Not.Null);
                Assert.That(state.HasPendingCleanup, Is.True);
                Assert.That(() => application.Dispose(), Throws.InvalidOperationException);
                Assert.That(owned.IsDisposed, Is.False);
                Assert.That(pending.InvocationCount, Is.EqualTo(1));
                Assert.That(calls, Is.EqualTo(terminalFailure
                    ? new[] { "terminal", "later" }
                    : new[] { "later" }), "Dependency shutdown must wait for the pending owner.");

                pending.CanComplete = true;
                if (terminalFailure)
                {
                    AggregateException last = Assert.ThrowsAsync<AggregateException>(
                        async () => await application.ShutdownAsync());
                    Assert.That(last.InnerExceptions, Is.EqualTo(new[] { terminal }));
                    AggregateException repeated = Assert.ThrowsAsync<AggregateException>(
                        async () => await application.ShutdownAsync());
                    Assert.That(repeated, Is.SameAs(last));
                }
                else
                {
                    await application.ShutdownAsync();
                    await application.ShutdownAsync();
                }

                Assert.That(state.HasPendingCleanup, Is.False);
                Assert.That(pending.InvocationCount, Is.EqualTo(2));
                Assert.That(calls, Is.EqualTo(terminalFailure
                    ? new[] { "terminal", "later", "completed" }
                    : new[] { "later", "completed" }));
                application.Dispose();
                Assert.That(owned.IsDisposed, Is.True);
            }
            finally
            {
                pending.CanComplete = true;
                try
                {
                    await application.ShutdownAsync();
                }
                catch (AggregateException)
                {
                }
                catch (ObjectDisposedException)
                {
                }

                application.Dispose();
            }
        }

        [Test]
        public async Task Shutdown_WhenRetryWaitIsCanceled_SharesAttemptAndRetainsOwnership()
        {
            RetryableHandler pending = new RetryableHandler();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(pending);
            IApplication application = builder.Build();
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                Assert.ThrowsAsync<AggregateException>(
                    async () => await application.ShutdownAsync());
                pending.CanComplete = true;
                pending.RetryCompletion = release.Task;
                using (CancellationTokenSource cancellation = new CancellationTokenSource())
                {
                    Task waiting = application.ShutdownAsync(cancellation.Token);
                    Task shared = application.ShutdownAsync();
                    cancellation.Cancel();
                    OperationCanceledException canceled = null;
                    try
                    {
                        await waiting;
                    }
                    catch (OperationCanceledException exception)
                    {
                        canceled = exception;
                    }

                    Assert.That(canceled, Is.Not.Null);
                    Assert.That(canceled.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(shared.IsCompleted, Is.False);
                    Assert.That(pending.InvocationCount, Is.EqualTo(2));
                    Assert.That(pending.ReceivedToken.CanBeCanceled, Is.False);
                    Assert.That(() => application.Dispose(), Throws.InvalidOperationException);
                    release.TrySetResult(true);
                    await shared;
                    Assert.That(((IShutdownCleanupState)application).HasPendingCleanup, Is.False);
                }
            }
            finally
            {
                pending.CanComplete = true;
                release.TrySetResult(true);
                await application.ShutdownAsync();
                application.Dispose();
            }
        }

        [TestCase(1, false, false)]
        [TestCase(2, false, false)]
        [TestCase(1, true, false)]
        [TestCase(1, false, true)]
        [TestCase(2, true, true)]
        public async Task Shutdown_WhenHandlerResolutionFails_RetainsOwnershipAndRecovers(
            int failuresBeforeSuccess, bool factoryFirst, bool terminalFailure)
        {
            List<string> calls = new List<string>();
            InvalidOperationException resolutionFailure = new InvalidOperationException("handler resolution failed");
            InvalidOperationException terminal = new InvalidOperationException("terminal shutdown failure");
            int attempts = 0;
            Func<IServiceProvider, IApplicationShutdownHandler> factory = _ =>
            {
                attempts++;
                if (attempts <= failuresBeforeSuccess)
                {
                    throw resolutionFailure;
                }

                return new RecordingHandler("factory", calls);
            };

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<DisposableService>();
            if (factoryFirst)
            {
                builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(factory);
            }

            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(new RecordingHandler("first", calls));
            if (!factoryFirst)
            {
                builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(factory);
            }

            IApplicationShutdownHandler last = terminalFailure
                ? (IApplicationShutdownHandler)new FailingHandler("last", calls, terminal)
                : new RecordingHandler("last", calls);
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(last);

            IApplication application = builder.Build();
            DisposableService owned = application.Services.GetRequiredService<DisposableService>();
            IShutdownCleanupState state = (IShutdownCleanupState)application;
            try
            {
                Assert.That(state.HasPendingCleanup, Is.False);
                for (int index = 0; index < failuresBeforeSuccess; index++)
                {
                    InvalidOperationException failure = Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await application.ShutdownAsync());

                    Assert.That(failure.InnerException, Is.SameAs(resolutionFailure));
                    Assert.That(attempts, Is.EqualTo(index + 1));
                    Assert.That(state.HasPendingCleanup, Is.True);
                    Assert.That(() => application.Dispose(), Throws.InvalidOperationException);
                    Assert.That(owned.IsDisposed, Is.False);
                    Assert.That(calls, Is.Empty);
                }

                if (terminalFailure)
                {
                    AggregateException recovered = Assert.ThrowsAsync<AggregateException>(
                        async () => await application.ShutdownAsync());
                    Assert.That(recovered.InnerExceptions, Is.EqualTo(new[] { terminal }));
                    AggregateException repeated = Assert.ThrowsAsync<AggregateException>(
                        async () => await application.ShutdownAsync());
                    Assert.That(repeated, Is.SameAs(recovered));
                }
                else
                {
                    await application.ShutdownAsync();
                    await application.ShutdownAsync();
                }

                Assert.That(attempts, Is.EqualTo(failuresBeforeSuccess + 1));
                Assert.That(calls, Is.EqualTo(factoryFirst
                    ? new[] { "last", "first", "factory" }
                    : new[] { "last", "factory", "first" }));
                Assert.That(state.HasPendingCleanup, Is.False);
                Assert.That(owned.IsDisposed, Is.False);
                application.Dispose();
                Assert.That(owned.IsDisposed, Is.True);
            }
            finally
            {
                if (!state.HasPendingCleanup)
                {
                    application.Dispose();
                }
            }
        }

        private sealed class RetryableHandler : IApplicationShutdownHandler, IShutdownCleanupState
        {
            public bool HasPendingCleanup { get; private set; } = true;
            public bool CanComplete { get; set; }
            public bool ReturnsWithoutFailure { get; set; }
            public Task RetryCompletion { get; set; } = Task.CompletedTask;
            public int InvocationCount { get; private set; }
            public CancellationToken ReceivedToken { get; private set; }

            public async Task ShutdownAsync(CancellationToken cancellationToken = default)
            {
                InvocationCount++;
                ReceivedToken = cancellationToken;
                if (!CanComplete)
                {
                    if (ReturnsWithoutFailure)
                    {
                        return;
                    }

                    throw new InvalidOperationException("retry-safe cleanup pending");
                }

                await RetryCompletion;
                HasPendingCleanup = false;
            }
        }

        private sealed class RecordingHandler : IApplicationShutdownHandler
        {
            private readonly string _name;
            private readonly List<string> _calls;

            public RecordingHandler(string name, List<string> calls)
            {
                _name = name;
                _calls = calls;
            }

            public Task ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                _calls.Add(_name);
                return Task.CompletedTask;
            }
        }

        private sealed class BlockingHandler : IApplicationShutdownHandler
        {
            private readonly TaskCompletionSource<bool> _started =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _completion =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Started => _started.Task;
            public CancellationToken ReceivedToken { get; private set; }
            public int InvocationCount { get; private set; }

            public Task ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                InvocationCount++;
                ReceivedToken = cancellationToken;
                _started.TrySetResult(true);
                return _completion.Task;
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }
        }
        private sealed class FailingHandler : IApplicationShutdownHandler
        {
            private readonly string _name;
            private readonly List<string> _calls;
            private readonly Exception _exception;

            public FailingHandler(
                string name,
                List<string> calls,
                Exception exception)
            {
                _name = name;
                _calls = calls;
                _exception = exception;
            }

            public Task ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                _calls.Add(_name);
                return Task.FromException(_exception);
            }
        }

        private sealed class DisposableService : IDisposable
        {
            public bool IsDisposed { get; private set; }

            public void Dispose()
            {
                IsDisposed = true;
            }
        }
    }
}
