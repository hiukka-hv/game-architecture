using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    internal sealed partial class UnityMainThreadDispatcher
    {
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
                    throw new InvalidOperationException("The main-thread operation is already queued.");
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

            protected PendingInvocation(UnityMainThreadDispatcher owner, CancellationToken cancellationToken)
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
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Task => _completion.Task;

            public ActionInvocation(UnityMainThreadDispatcher owner, Action action, CancellationToken cancellationToken)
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
                new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);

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
