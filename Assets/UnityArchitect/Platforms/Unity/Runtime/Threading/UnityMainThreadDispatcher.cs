using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    internal sealed class UnityMainThreadDispatcher :
        IMainThreadDispatcher
    {
        private readonly SynchronizationContext _context;
        private readonly int _mainThreadId;

        public bool IsMainThread =>
            Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        public UnityMainThreadDispatcher()
        {
            _context = SynchronizationContext.Current
                ?? throw new InvalidOperationException(
                    "Unity SynchronizationContext is not available. " +
                    "The dispatcher must be created on the Unity main thread.");

            _mainThreadId =
                Thread.CurrentThread.ManagedThreadId;
        }

        public void Post(
            Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            _context.Post(
                ExecutePostedAction,
                action);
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
                return Task.FromCanceled(
                    cancellationToken);
            }

            if (IsMainThread)
            {
                return ExecuteImmediately(action);
            }

            TaskCompletionSource<bool> completionSource =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            CancellationTokenRegistration registration =
                cancellationToken.Register(
                    () => completionSource.TrySetCanceled(
                        cancellationToken));

            ActionInvocationState state =
                new ActionInvocationState(
                    action,
                    cancellationToken,
                    completionSource,
                    registration);

            try
            {
                _context.Post(
                    ExecuteActionInvocation,
                    state);
            }
            catch (Exception exception)
            {
                registration.Dispose();
                completionSource.TrySetException(exception);
            }

            return completionSource.Task;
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
                return Task.FromCanceled<TResult>(
                    cancellationToken);
            }

            if (IsMainThread)
            {
                return ExecuteImmediately(function);
            }

            TaskCompletionSource<TResult> completionSource =
                new TaskCompletionSource<TResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            CancellationTokenRegistration registration =
                cancellationToken.Register(
                    () => completionSource.TrySetCanceled(
                        cancellationToken));

            FunctionInvocationState<TResult> state =
                new FunctionInvocationState<TResult>(
                    function,
                    cancellationToken,
                    completionSource,
                    registration);

            try
            {
                _context.Post(
                    ExecuteFunctionInvocation<TResult>,
                    state);
            }
            catch (Exception exception)
            {
                registration.Dispose();
                completionSource.TrySetException(exception);
            }

            return completionSource.Task;
        }

        private static Task ExecuteImmediately(
            Action action)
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
                return Task.FromResult(
                    function());
            }
            catch (Exception exception)
            {
                return Task.FromException<TResult>(
                    exception);
            }
        }

        private static void ExecutePostedAction(
            object state)
        {
            Action action = (Action)state;

            action();
        }

        private static void ExecuteActionInvocation(
            object state)
        {
            ActionInvocationState invocation =
                (ActionInvocationState)state;

            try
            {
                if (invocation.CancellationToken.IsCancellationRequested)
                {
                    invocation.CompletionSource.TrySetCanceled(
                        invocation.CancellationToken);

                    return;
                }

                invocation.Action();

                invocation.CompletionSource.TrySetResult(true);
            }
            catch (Exception exception)
            {
                invocation.CompletionSource.TrySetException(
                    exception);
            }
            finally
            {
                invocation.Registration.Dispose();
            }
        }

        private static void ExecuteFunctionInvocation<TResult>(
            object state)
        {
            FunctionInvocationState<TResult> invocation =
                (FunctionInvocationState<TResult>)state;

            try
            {
                if (invocation.CancellationToken.IsCancellationRequested)
                {
                    invocation.CompletionSource.TrySetCanceled(
                        invocation.CancellationToken);

                    return;
                }

                TResult result =
                    invocation.Function();

                invocation.CompletionSource.TrySetResult(
                    result);
            }
            catch (Exception exception)
            {
                invocation.CompletionSource.TrySetException(
                    exception);
            }
            finally
            {
                invocation.Registration.Dispose();
            }
        }

        private sealed class ActionInvocationState
        {
            public Action Action { get; }

            public CancellationToken CancellationToken { get; }

            public TaskCompletionSource<bool> CompletionSource { get; }

            public CancellationTokenRegistration Registration { get; }

            public ActionInvocationState(
                Action action,
                CancellationToken cancellationToken,
                TaskCompletionSource<bool> completionSource,
                CancellationTokenRegistration registration)
            {
                Action = action;
                CancellationToken = cancellationToken;
                CompletionSource = completionSource;
                Registration = registration;
            }
        }

        private sealed class FunctionInvocationState<TResult>
        {
            public Func<TResult> Function { get; }

            public CancellationToken CancellationToken { get; }

            public TaskCompletionSource<TResult> CompletionSource { get; }

            public CancellationTokenRegistration Registration { get; }

            public FunctionInvocationState(
                Func<TResult> function,
                CancellationToken cancellationToken,
                TaskCompletionSource<TResult> completionSource,
                CancellationTokenRegistration registration)
            {
                Function = function;
                CancellationToken = cancellationToken;
                CompletionSource = completionSource;
                Registration = registration;
            }
        }
    }
}
