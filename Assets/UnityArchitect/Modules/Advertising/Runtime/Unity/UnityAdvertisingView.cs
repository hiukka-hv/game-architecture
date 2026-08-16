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
        private bool _operationRunning;

        protected override string ConfiguredPlacementId => placementId;

        protected override AdvertisingBehavior RequiredBehavior =>
            AdvertisingBehavior.Display;

        public void Show()
        {
            _wantsToShow = true;

            if (IsInitialized && IsRuntimeActive)
            {
                Observe(ShowCoreAsync());
            }
        }

        public void Hide()
        {
            _wantsToShow = false;

            if (IsInitialized)
            {
                Observe(HideCoreAsync());
            }
        }

        public void DestroyAd()
        {
            _wantsToShow = false;

            if (IsInitialized)
            {
                Observe(DestroyCoreAsync());
            }
        }

        protected override void OnRuntimeActivated()
        {
            if (showOnEnable)
            {
                _wantsToShow = true;
            }

            if (_wantsToShow)
            {
                Observe(ShowCoreAsync());
            }
        }

        protected override void OnRuntimeDeactivated()
        {
            Observe(HideCoreAsync());
        }

        protected override void OnPlacementChanged(
            AdvertisingPlacementSnapshot snapshot)
        {
            if (snapshot.IsRemoved)
            {
                return;
            }

            if (_wantsToShow &&
                IsRuntimeActive &&
                !snapshot.IsVisible &&
                snapshot.Availability == AdvertisingAvailability.Ready)
            {
                Observe(ShowCoreAsync());
            }
        }

        private async Task ShowCoreAsync()
        {
            if (_operationRunning ||
                !_wantsToShow ||
                !IsRuntimeActive ||
                Service.IsRemoved(PlacementKey))
            {
                return;
            }

            _operationRunning = true;

            try
            {
                await Service.ShowDisplayAsync(
                    PlacementKey,
                    LifetimeToken);
            }
            finally
            {
                _operationRunning = false;
            }
        }

        private async Task HideCoreAsync()
        {
            if (!IsInitialized)
            {
                return;
            }

            await Service.SetDisplayVisibleAsync(
                PlacementKey,
                false,
                CancellationToken.None);
        }

        private async Task DestroyCoreAsync()
        {
            if (!IsInitialized)
            {
                return;
            }

            await Service.DestroyDisplayAsync(
                PlacementKey,
                CancellationToken.None);
        }

        private void OnValidate()
        {
            MigrateLegacyPlacement(ref placementId);
        }
    }
}
