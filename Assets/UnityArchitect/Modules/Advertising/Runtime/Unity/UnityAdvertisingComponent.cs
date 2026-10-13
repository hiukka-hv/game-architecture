using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingComponent : MonoBehaviour
    {
        [FormerlySerializedAs("placement")]
        [SerializeField, HideInInspector]
        private AdvertisingPlacementAsset legacyPlacement;

        private IAdvertisingService _service;
        private string _placementKey = string.Empty;
        private CancellationTokenSource _lifetime;
        private bool _entered;
        private bool _active;
        private bool _disposing;
        private bool _disposed;

        [Obsolete(
            "Advertising components now use PlacementId. Placement assets remain owned by the AdvertisingCatalog.")]
        public AdvertisingPlacementAsset Placement => legacyPlacement;
        public string PlacementId => _placementKey;
        public bool IsInitialized => _service != null && !_disposed;
        protected IAdvertisingService Service => _service;
        protected string PlacementKey => _placementKey;
        protected CancellationToken LifetimeToken =>
            _lifetime?.Token ?? CancellationToken.None;
        protected bool IsRuntimeActive => _active && !_disposed;
        protected bool IsRuntimeDisposing => _disposing;

        protected abstract string ConfiguredPlacementId { get; }
        protected abstract AdvertisingBehavior RequiredBehavior { get; }
        protected virtual string RequiredFormatKey => string.Empty;

        internal void Initialize(IAdvertisingService service)
        {
            if (_disposed || _disposing)
            {
                throw new ObjectDisposedException(name);
            }

            if (_service != null)
            {
                return;
            }

            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            string placementKey = ValidateConfiguration(service);
            _lifetime = new CancellationTokenSource();
            _service = service;
            _placementKey = placementKey;

            try
            {
                _service.Changed += HandleServiceChanged;
                OnInitialized();
            }
            catch (Exception initializationException)
            {
                try
                {
                    DisposeRuntime();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        $"Advertising component '{name}' failed during initialization and cleanup.",
                        initializationException,
                        cleanupException);
                }

                throw;
            }
        }

        internal void Enter()
        {
            if (_disposed || _disposing || _entered)
            {
                return;
            }

            if (_service == null)
            {
                throw new InvalidOperationException(
                    $"Advertising component '{name}' must be initialized before entering.");
            }

            _entered = true;

            if (isActiveAndEnabled)
            {
                ActivateRuntime();
            }
        }

        internal void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            try
            {
                DeactivateRuntime();
            }
            finally
            {
                _entered = false;
            }
        }

        internal void DisposeRuntime()
        {
            if (_disposed || _disposing)
            {
                return;
            }

            _disposing = true;
            List<Exception> exceptions = null;
            AttemptCleanup(Exit, ref exceptions);
            AttemptCleanup(OnDisposing, ref exceptions);
            _disposed = true;

            if (_service != null)
            {
                AttemptCleanup(
                    () => _service.Changed -= HandleServiceChanged,
                    ref exceptions);
            }

            if (_lifetime != null)
            {
                AttemptCleanup(() => _lifetime.Cancel(), ref exceptions);
                AttemptCleanup(_lifetime.Dispose, ref exceptions);
            }

            _lifetime = null;
            _service = null;
            _placementKey = string.Empty;
            AttemptCleanup(OnDisposed, ref exceptions);
            _disposing = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"Advertising component '{name}' failed while disposing.",
                    exceptions);
            }
        }

        private static void AttemptCleanup(Action cleanup, ref List<Exception> exceptions)
        {
            try
            {
                cleanup();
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

        protected virtual void OnInitialized()
        {
        }

        protected virtual void OnRuntimeActivated()
        {
        }

        protected virtual void OnRuntimeDeactivated()
        {
        }

        protected virtual void OnPlacementChanged(
            AdvertisingPlacementSnapshot snapshot)
        {
        }

        protected virtual void OnDisposed()
        {
        }

        protected virtual void OnDisposing()
        {
        }

        protected void MigrateLegacyPlacement(ref string placementId)
        {
            if (!string.IsNullOrWhiteSpace(placementId) ||
                legacyPlacement == null)
            {
                return;
            }

            legacyPlacement.Validate();
            placementId = legacyPlacement.PlacementKey;
            legacyPlacement = null;
        }

        protected async Task<AdvertisingOperationResult>
            PreparePlacementAsync()
        {
            if (!IsInitialized || _disposing)
            {
                return Operation(
                    AdvertisingOperationStatus.NotReady,
                    "Advertising component is not initialized.");
            }

            // The component can be disposed before an awaited provider operation resumes.
            IAdvertisingService service = Service;
            string placementKey = PlacementKey;
            CancellationToken lifetimeToken = LifetimeToken;
            var completion =
                new TaskCompletionSource<AdvertisingOperationResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            void HandleChanged(AdvertisingServiceSnapshot snapshot)
            {
                if (lifetimeToken.IsCancellationRequested || _disposing || _disposed)
                {
                    return;
                }

                AdvertisingOperationResult readiness =
                    EvaluateReadiness(snapshot);

                if (readiness != null)
                {
                    completion.TrySetResult(readiness);
                }
            }

            try
            {
                service.Changed += HandleChanged;
                AdvertisingOperationResult preload =
                    await service.PreloadAsync(
                        placementKey,
                        lifetimeToken);
                lifetimeToken.ThrowIfCancellationRequested();

                if (preload.Status == AdvertisingOperationStatus.Failed ||
                    preload.Status == AdvertisingOperationStatus.NotReady)
                {
                    return preload;
                }

                AdvertisingServiceSnapshot current = service.Current;

                if (preload.Status == AdvertisingOperationStatus.Skipped &&
                    (!current.TryGetPlacement(
                         placementKey,
                         out AdvertisingPlacementSnapshot skippedPlacement) ||
                     (skippedPlacement.Availability !=
                          AdvertisingAvailability.Ready &&
                      skippedPlacement.Availability !=
                          AdvertisingAvailability.Loading)))
                {
                    return preload;
                }

                HandleChanged(current);

                using (lifetimeToken.Register(
                           () => completion.TrySetCanceled()))
                {
                    AdvertisingOperationResult result = await completion.Task;
                    lifetimeToken.ThrowIfCancellationRequested();
                    return result;
                }
            }
            finally
            {
                service.Changed -= HandleChanged;
            }
        }

        protected void Observe(Task task)
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            ObserveAsync(task);
        }

        private async void ObserveAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void OnEnable()
        {
            if (_entered && !_disposed && !_disposing)
            {
                ActivateRuntime();
            }
        }

        private void OnDisable()
        {
            if (_entered && !_disposed)
            {
                DeactivateRuntime();
            }
        }

        private void OnDestroy()
        {
            DisposeRuntime();
        }

        private void ActivateRuntime()
        {
            if (_active)
            {
                return;
            }

            _active = true;
            OnRuntimeActivated();
        }

        private void DeactivateRuntime()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            OnRuntimeDeactivated();
        }

        private void HandleServiceChanged(
            AdvertisingServiceSnapshot snapshot)
        {
            if (_disposed || _disposing || snapshot == null)
            {
                return;
            }

            if (snapshot.TryGetPlacement(
                    _placementKey,
                    out AdvertisingPlacementSnapshot current))
            {
                OnPlacementChanged(current);
            }
        }

        private AdvertisingOperationResult EvaluateReadiness(
            AdvertisingServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return Operation(
                    AdvertisingOperationStatus.Failed,
                    "Advertising service returned no state.");
            }

            if (snapshot.State == AdvertisingServiceState.Failed ||
                snapshot.State == AdvertisingServiceState.Disposed)
            {
                return Operation(
                    AdvertisingOperationStatus.Failed,
                    string.IsNullOrWhiteSpace(snapshot.LastError)
                        ? "Advertising service is unavailable."
                        : snapshot.LastError);
            }

            if (!snapshot.CanRequestAds)
            {
                return Operation(
                    AdvertisingOperationStatus.NotReady,
                    "Advertising consent does not allow ad requests.");
            }

            if (!snapshot.TryGetPlacement(
                    PlacementKey,
                    out AdvertisingPlacementSnapshot placement))
            {
                return Operation(
                    AdvertisingOperationStatus.Failed,
                    $"Advertising placement '{PlacementKey}' is not available.");
            }

            if (placement.IsRemoved)
            {
                return Operation(
                    AdvertisingOperationStatus.Skipped,
                    "Advertising placement is removed.");
            }

            switch (placement.Availability)
            {
                case AdvertisingAvailability.Ready:
                    return Operation(
                        AdvertisingOperationStatus.Completed,
                        string.Empty);
                case AdvertisingAvailability.Unavailable:
                    return Operation(
                        AdvertisingOperationStatus.Failed,
                        string.IsNullOrWhiteSpace(snapshot.LastError)
                            ? "Advertising placement is unavailable."
                            : snapshot.LastError);
                case AdvertisingAvailability.Showing:
                    return Operation(
                        AdvertisingOperationStatus.NotReady,
                        "Advertising placement is already showing.");
                default:
                    return null;
            }
        }

        private AdvertisingOperationResult Operation(
            AdvertisingOperationStatus status,
            string message)
        {
            return new AdvertisingOperationResult(
                string.IsNullOrWhiteSpace(_placementKey)
                    ? ResolveConfiguredPlacementId()
                    : _placementKey,
                status,
                message);
        }

        private string ValidateConfiguration(IAdvertisingService service)
        {
            string placementId = AdvertisingPlacementId.Require(
                ResolveConfiguredPlacementId(),
                nameof(ConfiguredPlacementId));

            if (!service.Current.TryGetPlacement(
                    placementId,
                    out AdvertisingPlacementSnapshot placement))
            {
                throw new InvalidOperationException(
                    $"Advertising component '{name}' placement '{placementId}' is not registered in the active catalog.");
            }

            if (placement.Behavior != RequiredBehavior)
            {
                throw new InvalidOperationException(
                    $"Advertising component '{name}' requires {RequiredBehavior} behavior, but placement '{placementId}' uses {placement.Behavior}.");
            }

            if (!string.IsNullOrEmpty(RequiredFormatKey) &&
                !string.Equals(
                    placement.FormatKey,
                    RequiredFormatKey,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Advertising component '{name}' requires format " +
                    $"'{RequiredFormatKey}', but placement '{placementId}' " +
                    $"uses '{placement.FormatKey}'.");
            }

            return placementId;
        }

        private string ResolveConfiguredPlacementId()
        {
            return !string.IsNullOrWhiteSpace(ConfiguredPlacementId)
                ? ConfiguredPlacementId
                : legacyPlacement == null
                    ? string.Empty
                    : legacyPlacement.PlacementKey;
        }
    }
}
