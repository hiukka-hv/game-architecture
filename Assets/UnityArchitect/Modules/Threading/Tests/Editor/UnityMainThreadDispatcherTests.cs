using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading.Tests
{
    [TestFixture]
    public sealed class UnityMainThreadDispatcherTests
    {
        private IApplication _application;
        private IMainThreadDispatcher _dispatcher;
        private RecordingLog _log;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _application = null;
        }

        [Test]
        public void InvokeAsync_WhenOnMainThread_CompletesImmediatelyAndContainsFailure()
        {
            Create();
            int calls = 0;
            Task action = _dispatcher.InvokeAsync(() => calls++);
            Task<int> value = _dispatcher.InvokeAsync(() => 42);
            Task failure = _dispatcher.InvokeAsync(() => throw new InvalidOperationException("controlled"));
            Assert.That(_dispatcher.IsMainThread, Is.True);
            Assert.That(action.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(value.GetAwaiter().GetResult(), Is.EqualTo(42));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(failure.Exception.GetBaseException(), Is.TypeOf<InvalidOperationException>());
            Assert.Throws<ArgumentNullException>(() => _dispatcher.Post(null));
        }

        [Test]
        public void TryPost_WhenCapacityReached_RejectsWithoutExecutingWork()
        {
            Create(new UnityMainThreadDispatcherOptions(1, 1, 1000));
            int calls = 0;
            Assert.That(_dispatcher.TryPost(() => calls++), Is.True);
            Assert.That(_dispatcher.TryPost(() => calls++), Is.False);
            Assert.Throws<InvalidOperationException>(() => _dispatcher.Post(() => calls++));
            _application.Dispose();
            Assert.That(calls, Is.Zero);
            Assert.That(_dispatcher.TryPost(() => calls++), Is.False);
            Task rejected = _dispatcher.InvokeAsync(() => calls++);
            Assert.That(rejected.Exception.GetBaseException(), Is.TypeOf<ObjectDisposedException>());
        }

        [Test]
        public void InvokeAsync_WhenPreCanceled_DoesNotExecute()
        {
            Create();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                int calls = 0;
                Task action = _dispatcher.InvokeAsync(() => calls++, cancellation.Token);
                Task<int> value = _dispatcher.InvokeAsync(() => ++calls, cancellation.Token);
                Assert.That(action.IsCanceled, Is.True);
                Assert.That(value.IsCanceled, Is.True);
                Assert.That(calls, Is.Zero);
            }
        }

        [TestCase(0, 1, 1d)]
        [TestCase(1, 0, 1d)]
        [TestCase(1, 1, 0d)]
        [TestCase(1, 1, double.NaN)]
        [TestCase(1, 1, double.PositiveInfinity)]
        [TestCase(1, 1, 1001d)]
        public void Options_WhenInvalid_RejectBeforeComposition(int capacity, int operations, double milliseconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new UnityMainThreadDispatcherOptions(capacity, operations, milliseconds));
        }

        [UnityTest]
        public IEnumerator InvokeAsync_WhenCalledFromWorker_ExecutesOnMainThread()
        {
            Create();
            int mainThread = Thread.CurrentThread.ManagedThreadId;
            Task<int> worker = Task.Run(async () => await _dispatcher.InvokeAsync(
                () => Thread.CurrentThread.ManagedThreadId));
            yield return WaitFor(worker);
            Assert.That(worker.GetAwaiter().GetResult(), Is.EqualTo(mainThread));
        }

        [UnityTest]
        public IEnumerator Post_WhenCallbackThrows_ContinuesQueueInOrder()
        {
            Create(new UnityMainThreadDispatcherOptions(4, 1, 1000));
            int order = 0;
            _dispatcher.Post(() =>
            {
                Assert.That(order++, Is.Zero);
                throw new InvalidOperationException("controlled callback");
            });
            _dispatcher.Post(() => Assert.That(order++, Is.EqualTo(1)));
            float deadline = Time.realtimeSinceStartup + 5f;
            while (order < 2 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(order, Is.EqualTo(2));
            Assert.That(_log.ErrorCount, Is.EqualTo(1));
        }

        // The budget applies per PlayerLoop Update pass. In the Editor one
        // EditorApplication.update can contain more than one pass, so the
        // observer runs at PostLateUpdate, once after every Update pass.
        [UnityTest]
        public IEnumerator Post_WhenOperationBudgetIsOne_DispatchesAtMostOnePerPlayerLoopPass()
        {
            Create(new UnityMainThreadDispatcherOptions(4, 1, 1000));
            int calls = 0;
            PassObserver observer = new PassObserver(() => calls);
            Cysharp.Threading.Tasks.PlayerLoopHelper.AddAction(
                Cysharp.Threading.Tasks.PlayerLoopTiming.PostLateUpdate,
                observer);
            try
            {
                for (int index = 0; index < 3; index++)
                {
                    _dispatcher.Post(() => calls++);
                }

                float deadline = Time.realtimeSinceStartup + 5f;
                while (calls < 3 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                yield return null;
                Assert.That(calls, Is.EqualTo(3));
                Assert.That(observer.MaximumPerPass, Is.EqualTo(1));
            }
            finally
            {
                observer.Stop();
            }
        }

        private sealed class PassObserver : Cysharp.Threading.Tasks.IPlayerLoopItem
        {
            private readonly Func<int> _read;
            private int _last;
            private bool _stopped;

            public PassObserver(Func<int> read)
            {
                _read = read;
            }

            public int MaximumPerPass { get; private set; }

            public void Stop()
            {
                _stopped = true;
            }

            public bool MoveNext()
            {
                if (_stopped)
                {
                    return false;
                }

                int current = _read();
                MaximumPerPass = Math.Max(MaximumPerPass, current - _last);
                _last = current;
                return true;
            }
        }

        [UnityTest]
        public IEnumerator Dispose_WhenWorkerInvocationsPending_CancelsOrFaultsWithoutExecution()
        {
            Create(new UnityMainThreadDispatcherOptions(1024, 1, 1000));
            for (int index = 0; index < 1000; index++)
            {
                _dispatcher.Post(() => { });
            }
            int invoked = 0;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task canceled = null;
                Task<int> disposed = null;
                Task enqueue = Task.Run(() =>
                {
                    canceled = _dispatcher.InvokeAsync(() => Interlocked.Increment(ref invoked), cancellation.Token);
                    disposed = _dispatcher.InvokeAsync(() => Interlocked.Increment(ref invoked));
                });
                yield return WaitFor(enqueue);
                Assert.That(canceled.IsCompleted, Is.False, "The budgeted backlog must retain the invocation.");
                while (_dispatcher.TryPost(() => { }))
                {
                }
                cancellation.Cancel();
                Assert.That(canceled.IsCanceled, Is.True);
                Assert.That(_dispatcher.TryPost(() => { }), Is.True);
                _application.Dispose();
                _application.Dispose();
                Assert.That(disposed.Exception.GetBaseException(), Is.TypeOf<ObjectDisposedException>());
                Assert.That(invoked, Is.Zero);
            }
        }

        private void Create(UnityMainThreadDispatcherOptions options = null)
        {
            _log = new RecordingLog();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ILogService>(_log);
            new UnityMainThreadModule(options ?? UnityMainThreadDispatcherOptions.Default)
                .ConfigureServices(builder.Services);
            _application = builder.Build();
            _dispatcher = _application.Services.GetRequiredService<IMainThreadDispatcher>();
        }

        private static IEnumerator WaitFor(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(task.IsCompleted, Is.True, "Controlled worker did not complete before the deadline.");
            Assert.That(task.IsFaulted, Is.False, task.Exception?.ToString());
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
