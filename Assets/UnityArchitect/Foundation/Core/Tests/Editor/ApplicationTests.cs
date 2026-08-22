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
