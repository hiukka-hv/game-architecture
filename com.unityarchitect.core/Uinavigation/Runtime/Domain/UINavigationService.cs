using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public sealed partial class UINavigationService :
        IUIScreenNavigator,
        IUIPopupService,
        IDisposable
    {
        private readonly object _stateGate = new object();
        private readonly Func<IUINavigationTargetProvider>
            _targetProviderFactory;
        private readonly string _initialScreenRoute;
        private readonly List<Entry> _screens = new List<Entry>();
        private readonly List<Entry> _popups = new List<Entry>();
        private readonly Queue<QueuedPopup> _popupQueue =
            new Queue<QueuedPopup>();
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly TaskCompletionSource<bool> _shutdownCompletion =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        private Action[] _changedHandlers = Array.Empty<Action>();
        private int _activeOperation;
        private int _pendingOperationCount;
        private IUINavigationTargetProvider _targetProvider;
        private bool _initialized;
        private bool _initializing;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        string IUIScreenNavigator.CurrentRoute =>
            GetCurrentRoute(_screens);

        int IUIScreenNavigator.Depth =>
            GetDepth(_screens);

        bool IUIScreenNavigator.CanGoBack
        {
            get
            {
                lock (_stateGate)
                {
                    return _popups.Count > 0 ||
                           _screens.Count > 1;
                }
            }
        }

        string IUIPopupService.CurrentRoute =>
            GetCurrentRoute(_popups);

        int IUIPopupService.Depth =>
            GetDepth(_popups);

        int IUIPopupService.QueuedCount
        {
            get
            {
                lock (_stateGate)
                {
                    return CountActiveQueuedPopupsLocked();
                }
            }
        }

        public bool IsNavigating =>
            Volatile.Read(ref _activeOperation) != 0;

        public event Action Changed
        {
            add
            {
                if (value == null)
                {
                    return;
                }

                lock (_stateGate)
                {
                    Action[] handlers =
                        new Action[_changedHandlers.Length + 1];
                    Array.Copy(
                        _changedHandlers,
                        handlers,
                        _changedHandlers.Length);
                    handlers[handlers.Length - 1] = value;
                    _changedHandlers = handlers;
                }
            }
            remove
            {
                if (value == null)
                {
                    return;
                }

                lock (_stateGate)
                {
                    int index = Array.LastIndexOf(
                        _changedHandlers,
                        value);

                    if (index < 0)
                    {
                        return;
                    }

                    if (_changedHandlers.Length == 1)
                    {
                        _changedHandlers = Array.Empty<Action>();
                        return;
                    }

                    Action[] handlers =
                        new Action[_changedHandlers.Length - 1];
                    Array.Copy(
                        _changedHandlers,
                        0,
                        handlers,
                        0,
                        index);
                    Array.Copy(
                        _changedHandlers,
                        index + 1,
                        handlers,
                        index,
                        _changedHandlers.Length - index - 1);
                    _changedHandlers = handlers;
                }
            }
        }

        public UINavigationService(
            IUINavigationTargetProvider targetProvider,
            string initialScreenRoute)
        {
            _targetProvider = targetProvider
                ?? throw new ArgumentNullException(nameof(targetProvider));
            _initialScreenRoute =
                UINavigationRoute.Require(initialScreenRoute);

            try
            {
                Initialize();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal UINavigationService(
            Func<IUINavigationTargetProvider> targetProviderFactory,
            string initialScreenRoute)
        {
            _targetProviderFactory = targetProviderFactory
                ?? throw new ArgumentNullException(
                    nameof(targetProviderFactory));
            _initialScreenRoute =
                UINavigationRoute.Require(initialScreenRoute);
        }

        public void Initialize()
        {
            lock (_stateGate)
            {
                ThrowIfDisposedLocked();

                if (_initialized)
                {
                    return;
                }

                if (_initializing)
                {
                    throw new InvalidOperationException(
                        "UI Navigation service initialization is already " +
                        "in progress.");
                }

                _initializing = true;
            }

            UINavigationRequest request =
                new UINavigationRequest(_initialScreenRoute);
            IUINavigationTargetProvider targetProvider =
                _targetProvider;
            IUINavigationTargetLease lease = null;
            Entry entry = null;

            try
            {
                if (targetProvider == null)
                {
                    targetProvider = _targetProviderFactory();

                    if (targetProvider == null)
                    {
                        throw new InvalidOperationException(
                            "UI Navigation target provider factory " +
                            "returned no provider.");
                    }
                }

                lease = targetProvider.AcquireInitial(
                    _initialScreenRoute,
                    UINavigationLayer.Screen);
                entry = CreateEntry(
                    lease,
                    request,
                    UINavigationLayer.Screen,
                    0);
                lease = null;
                entry.EnterScope();

                lock (_stateGate)
                {
                    ThrowIfDisposedLocked();
                    _targetProvider = targetProvider;
                    _screens.Add(entry);
                    entry = null;
                    _initialized = true;
                    _initializing = false;
                }
            }
            catch (Exception initializationException)
            {
                Exception cleanupException = null;

                try
                {
                    entry?.Dispose();
                    lease?.Dispose();
                }
                catch (Exception exception)
                {
                    cleanupException = exception;
                }

                lock (_stateGate)
                {
                    _initializing = false;
                }

                if (cleanupException == null)
                {
                    throw;
                }

                throw new AggregateException(
                    "UI Navigation service initialization and cleanup " +
                    "failed.",
                    initializationException,
                    cleanupException);
            }

            NotifyChanged();
        }

        public Task PushAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                token => PushScreenCoreAsync(request, token),
                cancellationToken);
        }

        public Task ReplaceAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                token => ReplaceScreenCoreAsync(request, token),
                cancellationToken);
        }

        public Task<bool> PopAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                PopScreenCoreAsync,
                cancellationToken);
        }

        public Task<bool> BackAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                BackCoreAsync,
                cancellationToken);
        }

        public async Task PresentAsync(
            UINavigationRequest request,
            UIPopupPresentationMode mode =
                UIPopupPresentationMode.Enqueue,
            CancellationToken cancellationToken = default)
        {
            ValidatePopupMode(mode);
            EnsureInitializedForOperation();

            // Reject unknown routes before an enqueue changes observable state.
            _targetProvider.Validate(
                request.Route,
                UINavigationLayer.Popup);

            if (mode != UIPopupPresentationMode.Enqueue)
            {
                await ExecuteSerializedAsync(
                    token => PresentPopupCoreAsync(
                        request,
                        mode,
                        token),
                    cancellationToken);
                return;
            }

            QueuedPopup queuedPopup = null;
            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            bool ownsGate = false;

            try
            {
                await _operationGate.WaitAsync(operationSource.Token);
                ownsGate = true;
                Interlocked.Exchange(ref _activeOperation, 1);
                NotifyChanged();
                operationSource.Token.ThrowIfCancellationRequested();

                bool hasPopup;

                lock (_stateGate)
                {
                    hasPopup = _popups.Count > 0;
                }

                if (!hasPopup)
                {
                    await PresentPopupCoreAsync(
                        request,
                        UIPopupPresentationMode.Stack,
                        operationSource.Token);
                    return;
                }

                queuedPopup = new QueuedPopup(
                    this,
                    request,
                    cancellationToken,
                    _shutdownSource.Token);

                lock (_stateGate)
                {
                    ThrowIfOperationDisposedLocked();
                    _popupQueue.Enqueue(queuedPopup);
                }

                NotifyChanged();
            }
            finally
            {
                if (ownsGate)
                {
                    Interlocked.Exchange(ref _activeOperation, 0);
                    _operationGate.Release();
                    NotifyChanged();
                }

                operationSource.Dispose();
                EndOperation();
            }

            await queuedPopup.Completion;
        }

        public Task<bool> DismissAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                token => DismissPopupCoreAsync(
                    true,
                    token),
                cancellationToken);
        }

        public Task<bool> DismissAsync(
            string route,
            CancellationToken cancellationToken = default)
        {
            // CurrentRoute is null when no popup is shown, so a null route simply matches nothing.
            if (string.IsNullOrWhiteSpace(route))
            {
                return Task.FromResult(false);
            }

            string requiredRoute = new UINavigationRequest(route).Route;
            return ExecuteSerializedAsync(
                token => DismissPopupCoreAsync(
                    true,
                    token,
                    requiredRoute),
                cancellationToken);
        }

        public Task DismissAllAsync(
            bool clearQueue = true,
            CancellationToken cancellationToken = default)
        {
            return ExecuteSerializedAsync(
                token => DismissAllPopupsCoreAsync(
                    clearQueue,
                    !clearQueue,
                    token),
                cancellationToken);
        }

        public UINavigationSnapshot GetSnapshot()
        {
            lock (_stateGate)
            {
                return new UINavigationSnapshot(
                    CopyRoutes(_screens),
                    CopyRoutes(_popups),
                    CountActiveQueuedPopupsLocked(),
                    Volatile.Read(ref _activeOperation) != 0);
            }
        }
    }
}
