using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed class AdMobUnityMainThread
    {
        private readonly SynchronizationContext _context;
        private readonly int _threadId;

        public AdMobUnityMainThread()
        {
            _context = SynchronizationContext.Current
                ?? throw new InvalidOperationException(
                    "AdMob must be composed on the Unity main thread.");
            _threadId = Thread.CurrentThread.ManagedThreadId;
        }

        public bool IsCurrent =>
            Thread.CurrentThread.ManagedThreadId == _threadId;

        public void Post(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (IsCurrent)
            {
                action();
                return;
            }

            _context.Post(_ => action(), null);
        }

        public Task RunAsync(
            Action action,
            CancellationToken cancellationToken = default)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (IsCurrent)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }

            return RunPostedAsync(action, cancellationToken);
        }

        public Task<T> RunAsync<T>(
            Func<T> action,
            CancellationToken cancellationToken = default)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (IsCurrent)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(action());
            }

            return RunPostedAsync(action, cancellationToken);
        }

        private Task RunPostedAsync(
            Action action,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenRegistration registration =
                cancellationToken.Register(
                    () => completion.TrySetCanceled());

            _context.Post(
                _ =>
                {
                    try
                    {
                        if (!completion.Task.IsCompleted)
                        {
                            action();
                            completion.TrySetResult(true);
                        }
                    }
                    catch (Exception exception)
                    {
                        completion.TrySetException(exception);
                    }
                    finally
                    {
                        registration.Dispose();
                    }
                },
                null);
            return completion.Task;
        }

        private Task<T> RunPostedAsync<T>(
            Func<T> action,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenRegistration registration =
                cancellationToken.Register(
                    () => completion.TrySetCanceled());

            _context.Post(
                _ =>
                {
                    try
                    {
                        if (!completion.Task.IsCompleted)
                        {
                            completion.TrySetResult(action());
                        }
                    }
                    catch (Exception exception)
                    {
                        completion.TrySetException(exception);
                    }
                    finally
                    {
                        registration.Dispose();
                    }
                },
                null);
            return completion.Task;
        }
    }
}
