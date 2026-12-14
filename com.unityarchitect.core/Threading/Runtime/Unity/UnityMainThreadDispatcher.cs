using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    internal sealed partial class UnityMainThreadDispatcher :
        IMainThreadDispatcher,
        IPlayerLoopItem,
        IDisposable
    {
        private readonly object _gate = new object();
        private readonly int _mainThreadId;
        private readonly ILogService _log;
        private readonly UnityMainThreadDispatcherOptions _options;
        private readonly long _budgetTimestampTicks;
        private DispatchWorkItem _head;
        private DispatchWorkItem _tail;
        private int _queuedCount;
        private bool _pumpScheduled;
        private bool _disposed;

        public bool IsMainThread =>
            Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        public UnityMainThreadDispatcher(ILogService logging, UnityMainThreadDispatcherOptions options)
        {
            _log = logging
                ?.ForSource("MainThread")
                ?? throw new ArgumentNullException(nameof(logging));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("The dispatcher must be created on the Unity main thread.");
            }

            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            _budgetTimestampTicks = Math.Max(
                1L,
                (long)Math.Ceiling(
                    _options.MaximumMillisecondsPerUpdate *
                    Stopwatch.Frequency /
                    1000d));
        }

        public bool TryPost(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            EnqueueResult result =
                TryEnqueue(new PostedAction(action));
            return result == EnqueueResult.Accepted;
        }

        public void Post(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            EnqueueResult result =
                TryEnqueue(new PostedAction(action));
            if (result != EnqueueResult.Accepted)
            {
                throw CreateEnqueueException(result);
            }
        }

        public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }

            if (IsMainThread)
            {
                return IsDisposed
                    ? Task.FromException(new ObjectDisposedException( nameof(UnityMainThreadDispatcher)))
                    : ExecuteImmediately(action);
            }

            ActionInvocation invocation =
                new ActionInvocation(this, action, cancellationToken);
            EnqueueInvocation(invocation);
            return invocation.Task;
        }

        public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default)
        {
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<TResult>(cancellationToken);
            }

            if (IsMainThread)
            {
                return IsDisposed
                    ? Task.FromException<TResult>(new ObjectDisposedException( nameof(UnityMainThreadDispatcher)))
                    : ExecuteImmediately(function);
            }

            FunctionInvocation<TResult> invocation =
                new FunctionInvocation<TResult>(this, function, cancellationToken);
            EnqueueInvocation(invocation);
            return invocation.Task;
        }

        public bool MoveNext()
        {
            long startedAt = Stopwatch.GetTimestamp();
            int processed = 0;

            while (processed <
                   _options.MaximumOperationsPerUpdate)
            {
                if (processed > 0 &&
                    Stopwatch.GetTimestamp() - startedAt >=
                    _budgetTimestampTicks)
                {
                    break;
                }

                DispatchWorkItem item = TakeNext();
                if (item == null)
                {
                    return false;
                }

                ExecuteWorkItem(item);
                processed++;
            }

            return KeepPumpAlive();
        }

        public void Dispose()
        {
            DispatchWorkItem[] pending;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                if (!IsMainThread)
                {
                    throw new InvalidOperationException(
                        "The dispatcher must be disposed on the Unity main " +
                        "thread after required async cleanup has completed.");
                }

                _disposed = true;
                _pumpScheduled = false;
                pending = new DispatchWorkItem[_queuedCount];

                int index = 0;
                while (_head != null)
                {
                    DispatchWorkItem item = _head;
                    RemoveLocked(item);
                    pending[index++] = item;
                }
            }

            List<Exception> exceptions = null;

            for (int index = 0; index < pending.Length; index++)
            {
                try
                {
                    pending[index].FailForDisposal();
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more pending main-thread operations failed " +
                    "while the dispatcher was being disposed.",
                    exceptions);
            }
        }

        private void EnqueueInvocation(PendingInvocation invocation)
        {
            try
            {
                invocation.RegisterCancellation();

                if (invocation.IsCompleted)
                {
                    return;
                }

                EnqueueResult result = TryEnqueue(invocation);
                if (result != EnqueueResult.Accepted &&
                    result != EnqueueResult.Completed)
                {
                    invocation.Fail(CreateEnqueueException(result));
                }
            }
            catch (Exception exception)
            {
                invocation.Fail(exception);
            }
        }

        private EnqueueResult TryEnqueue(DispatchWorkItem item)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return EnqueueResult.Disposed;
                }

                if (item.IsCompleted)
                {
                    return EnqueueResult.Completed;
                }

                if (_queuedCount >=
                    _options.MaximumPendingOperations)
                {
                    return EnqueueResult.Full;
                }

                EnqueueLocked(item);

                if (_pumpScheduled)
                {
                    return EnqueueResult.Accepted;
                }

                try
                {
                    PlayerLoopHelper.AddAction(PlayerLoopTiming.Update, this);
                    _pumpScheduled = true;
                    return EnqueueResult.Accepted;
                }
                catch
                {
                    RemoveLocked(item);
                    throw;
                }
            }
        }

        private DispatchWorkItem TakeNext()
        {
            lock (_gate)
            {
                if (_disposed || _head == null)
                {
                    _pumpScheduled = false;
                    return null;
                }

                DispatchWorkItem item = _head;
                RemoveLocked(item);
                return item;
            }
        }

        private bool KeepPumpAlive()
        {
            lock (_gate)
            {
                if (_disposed || _queuedCount == 0)
                {
                    _pumpScheduled = false;
                    return false;
                }

                return true;
            }
        }

        private void Remove(DispatchWorkItem item)
        {
            lock (_gate)
            {
                RemoveLocked(item);
            }
        }

        private void EnqueueLocked(DispatchWorkItem item)
        {
            item.Attach(_tail);

            if (_tail == null)
            {
                _head = item;
            }
            else
            {
                _tail.Next = item;
            }

            _tail = item;
            _queuedCount++;
        }

        private void RemoveLocked(DispatchWorkItem item)
        {
            if (!item.IsQueued)
            {
                return;
            }

            DispatchWorkItem previous = item.Previous;
            DispatchWorkItem next = item.Next;

            if (previous == null)
            {
                _head = next;
            }
            else
            {
                previous.Next = next;
            }

            if (next == null)
            {
                _tail = previous;
            }
            else
            {
                next.Previous = previous;
            }

            item.Detach();
            _queuedCount--;
        }

        private void ExecuteWorkItem(DispatchWorkItem item)
        {
            try
            {
                item.Execute();
            }
            catch (Exception exception)
            {
                LogDispatchFailure(exception);
            }
        }

        private void LogDispatchFailure(Exception exception)
        {
            try
            {
                _log.Error("A queued main-thread operation failed.", exception);
            }
            catch (Exception loggingException)
            {
                UnityEngine.Debug.LogException(
                    new AggregateException(
                        "A main-thread operation and its error logger both " +
                        "failed.",
                        exception,
                        loggingException));
            }
        }

        private bool IsDisposed
        {
            get
            {
                lock (_gate)
                {
                    return _disposed;
                }
            }
        }

        private Exception CreateEnqueueException(EnqueueResult result)
        {
            switch (result)
            {
                case EnqueueResult.Disposed:
                    return new ObjectDisposedException(nameof(UnityMainThreadDispatcher));
                case EnqueueResult.Full:
                    return new InvalidOperationException(
                        "The main-thread dispatch queue reached its capacity " +
                        $"of {_options.MaximumPendingOperations} operations.");
                default:
                    return new InvalidOperationException("The main-thread operation could not be queued.");
            }
        }

        private static Task ExecuteImmediately(Action action)
        {
            try
            {
                action();
                return Task.CompletedTask;
            }
            catch (Exception exception)
            {
                return Task.FromException(exception);
            }
        }

        private static Task<TResult> ExecuteImmediately<TResult>(Func<TResult> function)
        {
            try
            {
                return Task.FromResult(function());
            }
            catch (Exception exception)
            {
                return Task.FromException<TResult>(exception);
            }
        }
    }
}
