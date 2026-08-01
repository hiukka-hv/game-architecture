using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    internal sealed class UnityMainThreadDispatcher :
        IMainThreadDispatcher,
        IDisposable
    {
        private readonly object _gate = new object();
        private readonly SynchronizationContext _context;
        private readonly int _mainThreadId;
        private readonly ILogger _logger;
        private readonly HashSet<PendingInvocation> _pending =
            new HashSet<PendingInvocation>();
        private bool _disposed;

        public bool IsMainThread =>
            Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        public UnityMainThreadDispatcher(ILogger logger)
        {
            _logger = logger
                ?? throw new ArgumentNullException(nameof(logger));

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "The dispatcher must be created on the Unity main thread.");
            }

            _context = SynchronizationContext.Current
                ?? throw new InvalidOperationException(
                    "Unity SynchronizationContext is not available. " +
                    "The dispatcher must be created on the Unity main thread.");
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public void Post(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            lock (_gate)
            {
                ThrowIfDisposed();
                _context.Post(ExecutePostedAction, action);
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
            return PostInvocation(invocation)
                ? invocation.Task
                : Task.FromException(
                    new ObjectDisposedException(
                        nameof(UnityMainThreadDispatcher)));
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
            return PostInvocation(invocation)
                ? invocation.Task
                : Task.FromException<TResult>(
                    new ObjectDisposedException(
                        nameof(UnityMainThreadDispatcher)));
        }

        public void Dispose()
        {
            PendingInvocation[] pending;
            List<Exception> exceptions = null;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                pending = new PendingInvocation[_pending.Count];
                _pending.CopyTo(pending);
                _pending.Clear();
            }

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
                    "One or more pending main-thread invocations failed " +
                    "while the dispatcher was being disposed.",
                    exceptions);
            }
        }

        private bool PostInvocation(PendingInvocation invocation)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return false;
                }

                _pending.Add(invocation);
            }

            try
            {
                invocation.RegisterCancellation();
                _context.Post(ExecuteInvocation, invocation);
                return true;
            }
            catch (Exception exception)
            {
                invocation.Fail(exception);
                return true;
            }
        }

        private void ExecutePostedAction(object state)
        {
            try
            {
                ((Action)state)();
            }
            catch (Exception exception)
            {
                _logger.Log(
                    LogLevel.Error,
                    "A posted main-thread action failed.",
                    exception);
            }
        }

        private static void ExecuteInvocation(object state)
        {
            ((PendingInvocation)state).Execute();
        }

        private void Remove(PendingInvocation invocation)
        {
            lock (_gate)
            {
                _pending.Remove(invocation);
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

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityMainThreadDispatcher));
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

        private abstract class PendingInvocation
        {
            private readonly object _registrationGate = new object();
            private readonly UnityMainThreadDispatcher _owner;
            private CancellationTokenRegistration _registration;
            private bool _registrationAssigned;
            private int _claimed;

            protected CancellationToken CancellationToken { get; }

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

                lock (_registrationGate)
                {
                    if (Volatile.Read(ref _claimed) != 0)
                    {
                        registration.Dispose();
                        return;
                    }

                    _registration = registration;
                    _registrationAssigned = true;
                }
            }

            public abstract void Execute();

            public void Fail(Exception exception)
            {
                if (!TryClaim())
                {
                    return;
                }

                SetException(exception);
                Finish();
            }

            public void FailForDisposal()
            {
                Fail(
                    new ObjectDisposedException(
                        nameof(UnityMainThreadDispatcher),
                        "The dispatcher was disposed before the " +
                        "invocation reached the main thread."));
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
