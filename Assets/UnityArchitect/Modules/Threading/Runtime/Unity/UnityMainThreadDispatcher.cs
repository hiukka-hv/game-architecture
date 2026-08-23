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
    internal sealed class UnityMainThreadDispatcher :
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

        public UnityMainThreadDispatcher(
            ILogService logging,
            UnityMainThreadDispatcherOptions options)
        {
            _log = logging
                ?.ForSource("MainThread")
                ?? throw new ArgumentNullException(nameof(logging));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "The dispatcher must be created on the Unity main thread.");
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

        public Task InvokeAsync(
            Action action,
            CancellationToken cancellationToken = default)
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
                    ? Task.FromException(
                        new ObjectDisposedException(
                            nameof(UnityMainThreadDispatcher)))
                    : ExecuteImmediately(action);
            }

            ActionInvocation invocation =
                new ActionInvocation(
                    this,
                    action,
                    cancellationToken);
            EnqueueInvocation(invocation);
            return invocation.Task;
        }

        public Task<TResult> InvokeAsync<TResult>(
            Func<TResult> function,
            CancellationToken cancellationToken = default)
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
                    ? Task.FromException<TResult>(
                        new ObjectDisposedException(
                            nameof(UnityMainThreadDispatcher)))
                    : ExecuteImmediately(function);
            }

            FunctionInvocation<TResult> invocation =
                new FunctionInvocation<TResult>(
                    this,
                    function,
                    cancellationToken);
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

        private void EnqueueInvocation(
            PendingInvocation invocation)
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
                    invocation.Fail(
                        CreateEnqueueException(result));
                }
            }
            catch (Exception exception)
            {
                invocation.Fail(exception);
            }
        }

        private EnqueueResult TryEnqueue(
            DispatchWorkItem item)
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
                    PlayerLoopHelper.AddAction(
                        PlayerLoopTiming.Update,
                        this);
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
                _log.Error(
                    "A queued main-thread operation failed.",
                    exception);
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

        private Exception CreateEnqueueException(
            EnqueueResult result)
        {
            switch (result)
            {
                case EnqueueResult.Disposed:
                    return new ObjectDisposedException(
                        nameof(UnityMainThreadDispatcher));
                case EnqueueResult.Full:
                    return new InvalidOperationException(
                        "The main-thread dispatch queue reached its capacity " +
                        $"of {_options.MaximumPendingOperations} operations.");
                default:
                    return new InvalidOperationException(
                        "The main-thread operation could not be queued.");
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

        private static Task<TResult> ExecuteImmediately<TResult>(
            Func<TResult> function)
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

        private enum EnqueueResult
        {
            Accepted,
            Completed,
            Full,
            Disposed
        }

        private abstract class DispatchWorkItem
        {
            public DispatchWorkItem Previous { get; set; }

            public DispatchWorkItem Next { get; set; }

            public bool IsQueued { get; private set; }

            public virtual bool IsCompleted => false;

            public void Attach(DispatchWorkItem previous)
            {
                if (IsQueued)
                {
                    throw new InvalidOperationException(
                        "The main-thread operation is already queued.");
                }

                Previous = previous;
                Next = null;
                IsQueued = true;
            }

            public void Detach()
            {
                Previous = null;
                Next = null;
                IsQueued = false;
            }

            public abstract void Execute();

            public abstract void FailForDisposal();
        }

        private sealed class PostedAction : DispatchWorkItem
        {
            private readonly Action _action;

            public PostedAction(Action action)
            {
                _action = action;
            }

            public override void Execute()
            {
                _action();
            }

            public override void FailForDisposal()
            {
            }
        }

        private abstract class PendingInvocation : DispatchWorkItem
        {
            private readonly object _registrationGate = new object();
            private readonly UnityMainThreadDispatcher _owner;
            private CancellationTokenRegistration _registration;
            private bool _registrationAssigned;
            private int _claimed;

            protected CancellationToken CancellationToken { get; }

            public override bool IsCompleted =>
                Volatile.Read(ref _claimed) != 0;

            protected PendingInvocation(
                UnityMainThreadDispatcher owner,
                CancellationToken cancellationToken)
            {
                _owner = owner;
                CancellationToken = cancellationToken;
            }

            public void RegisterCancellation()
            {
                if (!CancellationToken.CanBeCanceled)
                {
                    return;
                }

                CancellationTokenRegistration registration =
                    CancellationToken.Register(Cancel);
                bool disposeRegistration = false;

                lock (_registrationGate)
                {
                    if (Volatile.Read(ref _claimed) != 0)
                    {
                        disposeRegistration = true;
                    }
                    else
                    {
                        _registration = registration;
                        _registrationAssigned = true;
                    }
                }

                if (disposeRegistration)
                {
                    registration.Dispose();
                }
            }

            public void Fail(Exception exception)
            {
                if (!TryClaim())
                {
                    return;
                }

                SetException(exception);
                Finish();
            }

            public override void FailForDisposal()
            {
                Fail(
                    new ObjectDisposedException(
                        nameof(UnityMainThreadDispatcher),
                        "The dispatcher was disposed before the operation " +
                        "reached the Unity main thread."));
            }

            protected bool TryClaim()
            {
                return Interlocked.CompareExchange(
                           ref _claimed,
                           1,
                           0) == 0;
            }

            protected void Finish()
            {
                _owner.Remove(this);

                CancellationTokenRegistration registration = default;
                bool disposeRegistration;

                lock (_registrationGate)
                {
                    disposeRegistration = _registrationAssigned;
                    registration = _registration;
                    _registrationAssigned = false;
                }

                if (disposeRegistration)
                {
                    registration.Dispose();
                }
            }

            protected abstract void SetCanceled();

            protected abstract void SetException(Exception exception);

            private void Cancel()
            {
                if (!TryClaim())
                {
                    return;
                }

                SetCanceled();
                Finish();
            }
        }

        private sealed class ActionInvocation : PendingInvocation
        {
            private readonly Action _action;
            private readonly TaskCompletionSource<bool> _completion =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Task => _completion.Task;

            public ActionInvocation(
                UnityMainThreadDispatcher owner,
                Action action,
                CancellationToken cancellationToken)
                : base(owner, cancellationToken)
            {
                _action = action;
            }

            public override void Execute()
            {
                if (!TryClaim())
                {
                    return;
                }

                try
                {
                    _action();
                    _completion.TrySetResult(true);
                }
                catch (Exception exception)
                {
                    _completion.TrySetException(exception);
                }
                finally
                {
                    Finish();
                }
            }

            protected override void SetCanceled()
            {
                _completion.TrySetCanceled(CancellationToken);
            }

            protected override void SetException(Exception exception)
            {
                _completion.TrySetException(exception);
            }
        }

        private sealed class FunctionInvocation<TResult> :
            PendingInvocation
        {
            private readonly Func<TResult> _function;
            private readonly TaskCompletionSource<TResult> _completion =
                new TaskCompletionSource<TResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Task<TResult> Task => _completion.Task;

            public FunctionInvocation(
                UnityMainThreadDispatcher owner,
                Func<TResult> function,
                CancellationToken cancellationToken)
                : base(owner, cancellationToken)
            {
                _function = function;
            }

            public override void Execute()
            {
                if (!TryClaim())
                {
                    return;
                }

                try
                {
                    _completion.TrySetResult(_function());
                }
                catch (Exception exception)
                {
                    _completion.TrySetException(exception);
                }
                finally
                {
                    Finish();
                }
            }

            protected override void SetCanceled()
            {
                _completion.TrySetCanceled(CancellationToken);
            }

            protected override void SetException(Exception exception)
            {
                _completion.TrySetException(exception);
            }
        }
    }
}
