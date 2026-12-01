using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu("Unity Architect/Advertising/Fullscreen Ad")]
    [DisallowMultipleComponent]
    public sealed class UnityAdvertisingFullscreen :
        UnityAdvertisingComponent
    {
        [AdvertisingPlacementId(AdvertisingBehavior.Fullscreen)]
        [SerializeField]
        private string placementId;

        [SerializeField]
        private UnityEvent completed = new UnityEvent();

        [SerializeField]
        private UnityEvent skipped = new UnityEvent();

        [SerializeField]
        private UnityEvent failed = new UnityEvent();

        private bool _showRunning;

        protected override string ConfiguredPlacementId => placementId;

        protected override AdvertisingBehavior RequiredBehavior =>
            AdvertisingBehavior.Fullscreen;

        public void Show()
        {
            if (!IsInitialized || !IsRuntimeActive || _showRunning)
            {
                return;
            }

            Observe(ShowCoreAsync());
        }

        private async Task ShowCoreAsync()
        {
            _showRunning = true;
            IAdvertisingService service = Service;
            string key = PlacementKey;
            CancellationToken lifetimeToken = LifetimeToken;

            try
            {
                AdvertisingOperationResult preload =
                    await PreparePlacementAsync();
                lifetimeToken.ThrowIfCancellationRequested();
                if (!IsRuntimeActive || IsRuntimeDisposing)
                {
                    return;
                }

                if (!preload.Succeeded &&
                    preload.Status != AdvertisingOperationStatus.Skipped)
                {
                    failed.Invoke();
                    return;
                }

                AdvertisingShowResult result = await service.ShowAsync(key, lifetimeToken);
                lifetimeToken.ThrowIfCancellationRequested();
                if (!IsInitialized || IsRuntimeDisposing)
                {
                    return;
                }

                if (result.Succeeded)
                {
                    completed.Invoke();
                }
                else if (result.Status == AdvertisingShowStatus.Skipped)
                {
                    skipped.Invoke();
                }
                else
                {
                    failed.Invoke();
                }
            }
            finally
            {
                _showRunning = false;
            }
        }

        private void OnValidate()
        {
            MigrateLegacyPlacement(ref placementId);
        }
    }
}
