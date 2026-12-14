using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public sealed partial class UINavigationService
    {

        private sealed class Entry : IDisposable
        {
            private IUINavigationTargetLease _lease;

            public IUINavigationTarget Target =>
                _lease.Target;

            public UINavigationRequest Request { get; }
            public int Order { get; }

            public Entry(
                IUINavigationTargetLease lease,
                UINavigationRequest request,
                int order)
            {
                _lease = lease
                    ?? throw new ArgumentNullException(nameof(lease));
                Request = request;
                Order = order;
            }

            public void EnterScope()
            {
                (_lease as IUINavigationScopedTargetLease)?.EnterScope();
            }

            public UINavigationContext CreateContext(
                UINavigationOperation operation)
            {
                return new UINavigationContext(
                    Request,
                    Target.Layer,
                    operation,
                    Order);
            }

            public void Dispose()
            {
                IUINavigationTargetLease lease =
                    Interlocked.Exchange(ref _lease, null);
                lease?.Dispose();
            }
        }

        private sealed class QueuedPopup : IDisposable
        {
            private readonly UINavigationService _owner;
            private readonly CancellationTokenSource _source;
            private readonly TaskCompletionSource<bool> _completionSource;
            private readonly CancellationTokenRegistration _registration;

            public UINavigationRequest Request { get; }

            public CancellationToken Token =>
                _source.Token;

            public Task Completion =>
                _completionSource.Task;

            public bool IsCompleted =>
                _completionSource.Task.IsCompleted;

            public QueuedPopup(
                UINavigationService owner,
                UINavigationRequest request,
                CancellationToken cancellationToken,
                CancellationToken shutdownToken)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
                Request = request;
                _completionSource =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                _source = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    shutdownToken);
                _registration = _source.Token.Register(OnCanceled);
            }

            public void Cancel()
            {
                _source.Cancel();
            }

            public void TrySetResult()
            {
                if (_completionSource.TrySetResult(true))
                {
                    _owner.NotifyChanged();
                }
            }

            public void TrySetCanceled(
                CancellationToken cancellationToken)
            {
                if (_completionSource.TrySetCanceled(cancellationToken))
                {
                    _owner.NotifyChanged();
                }
            }

            public void TrySetException(Exception exception)
            {
                if (_completionSource.TrySetException(exception))
                {
                    _owner.NotifyChanged();
                }
            }

            private void OnCanceled()
            {
                TrySetCanceled(_source.Token);
            }

            public void Dispose()
            {
                _registration.Dispose();
                _source.Dispose();
            }
        }
    }
}
