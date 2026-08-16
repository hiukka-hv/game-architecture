using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu("Unity Architect/Advertising/Rewarded Ad")]
    [DisallowMultipleComponent]
    public sealed class UnityAdvertisingRewarded :
        UnityAdvertisingComponent
    {
        [AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]
        [SerializeField]
        private string placementId;

        [SerializeField]
        private UnityEvent rewardGranted = new UnityEvent();

        [SerializeField]
        private UnityEvent closed = new UnityEvent();

        [SerializeField]
        private UnityEvent failed = new UnityEvent();

        private bool _showRunning;

        protected override string ConfiguredPlacementId => placementId;

        protected override AdvertisingBehavior RequiredBehavior =>
            AdvertisingBehavior.Rewarded;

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

            try
            {
                AdvertisingOperationResult preload =
                    await PreparePlacementAsync();

                if (!preload.Succeeded &&
                    preload.Status != AdvertisingOperationStatus.Skipped)
                {
                    failed.Invoke();
                    return;
                }

                AdvertisingShowResult result = await Service.ShowAsync(
                    PlacementKey,
                    LifetimeToken);

                if (result.RewardEarned)
                {
                    rewardGranted.Invoke();
                }
                else if (!result.Succeeded)
                {
                    failed.Invoke();
                }

                closed.Invoke();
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
