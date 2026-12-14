using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu("Unity Architect/Advertising/Display Ad")]
    [DisallowMultipleComponent]
    public sealed class UnityAdvertisingView : UnityAdvertisingComponent
    {
        [AdvertisingPlacementId(AdvertisingBehavior.Display)]
        [SerializeField]
        private string placementId;

        [SerializeField]
        private bool showOnEnable;

        private bool _wantsToShow;
        private bool _reconcileRunning;
        private bool _reconcileRequested;
        private bool _destroyRequested;
        private bool _shutdownRequested;

        protected override string ConfiguredPlacementId => placementId;

        protected override AdvertisingBehavior RequiredBehavior =>
            AdvertisingBehavior.Display;

        public void Show()
        {
            _wantsToShow = true;
            RequestReconcile();
        }

        public void Hide()
        {
            _wantsToShow = false;
            RequestReconcile();
        }

        public void DestroyAd()
        {
            _wantsToShow = false;
            _destroyRequested = true;
            RequestReconcile();
        }

        protected override void OnRuntimeActivated()
        {
            if (showOnEnable)
            {
                _wantsToShow = true;
            }

            RequestReconcile();
        }

        protected override void OnRuntimeDeactivated()
        {
            if (!IsRuntimeDisposing)
            {
                RequestReconcile();
            }
        }

        protected override void OnDisposing()
        {
            _shutdownRequested = true;
            _wantsToShow = false;
            _destroyRequested = true;
            RequestReconcile();
        }

        protected override void OnPlacementChanged(AdvertisingPlacementSnapshot snapshot)
        {
            if (!_reconcileRunning && !snapshot.IsRemoved && _wantsToShow && IsRuntimeActive &&
                !snapshot.IsVisible && snapshot.Availability == AdvertisingAvailability.Ready)
            {
                RequestReconcile();
            }
        }

        private void RequestReconcile()
        {
            if (!IsInitialized)
            {
                return;
            }

            _reconcileRequested = true;
            if (!_reconcileRunning)
            {
                Observe(ReconcileAsync(Service, PlacementKey, LifetimeToken));
            }
        }

        private async Task ReconcileAsync(IAdvertisingService service, string key, CancellationToken lifetimeToken)
        {
            _reconcileRunning = true;
            try
            {
                while (_reconcileRequested)
                {
                    _reconcileRequested = false;
                    bool destroy = _destroyRequested;
                    _destroyRequested = false;

                    try
                    {
                        if (destroy)
                        {
                            await service.DestroyDisplayAsync(key, CancellationToken.None);
                            if (!_shutdownRequested && _wantsToShow && IsRuntimeActive)
                            {
                                _reconcileRequested = true;
                            }
                        }
                        else if (!_shutdownRequested && _wantsToShow && IsRuntimeActive && !service.IsRemoved(key))
                        {
                            await service.ShowDisplayAsync(key, lifetimeToken);
                        }
                        else
                        {
                            await service.SetDisplayVisibleAsync(key, false, CancellationToken.None);
                        }
                    }
                    catch (System.OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
                    {
                        // A queued shutdown destroy still owns the final display intent.
                    }
                    catch (System.Exception exception)
                    {
                        Debug.LogException(exception, this);
                    }
                }
            }
            finally
            {
                _reconcileRunning = false;
            }
        }

        private void OnValidate()
        {
            MigrateLegacyPlacement(ref placementId);
        }
    }
}
