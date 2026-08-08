using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed class MaxAdvertisingPlacement
    {
        public AdvertisingPlacementDefinition Definition { get; }
        public string AdUnitId { get; }
        public MaxAdvertisingPlacementOptions Options { get; }
        public AdvertisingAvailability Availability { get; set; }
        public bool IsVisible { get; set; }
        public bool IsCreated { get; set; }
        public int RetryAttempt { get; set; }
        public int RetryGeneration { get; set; }

        public MaxAdvertisingPlacement(
            AdvertisingPlacementDefinition definition,
            string adUnitId,
            MaxAdvertisingPlacementOptions options)
        {
            Definition = definition
                ?? throw new ArgumentNullException(nameof(definition));
            AdUnitId = string.IsNullOrWhiteSpace(adUnitId)
                ? string.Empty
                : adUnitId.Trim();
            Options = options
                ?? throw new ArgumentNullException(nameof(options));
            Availability = definition.Enabled && AdUnitId.Length > 0
                ? AdvertisingAvailability.Unknown
                : AdvertisingAvailability.Unavailable;
        }

        public AdvertisingPlacementSnapshot CreateSnapshot()
        {
            return new AdvertisingPlacementSnapshot(
                Definition.Id,
                Definition.Format,
                Availability,
                IsVisible);
        }

        public static string SelectAdUnitId(
            AdvertisingPlacementAsset entry)
        {
            if (entry == null)
            {
                return string.Empty;
            }

#if UNITY_IOS
            return Normalize(entry.AppleAdUnitId);
#elif UNITY_ANDROID
            return Normalize(entry.AndroidAdUnitId);
#else
            string android = Normalize(entry.AndroidAdUnitId);
            return android.Length > 0
                ? android
                : Normalize(entry.AppleAdUnitId);
#endif
        }

        public static string SelectAdUnitId(
            AdvertisingPlacementDefinition definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }

#if UNITY_IOS
            return Normalize(definition.AppleAdUnitId);
#elif UNITY_ANDROID
            return Normalize(definition.AndroidAdUnitId);
#else
            string android = Normalize(definition.AndroidAdUnitId);
            return android.Length > 0
                ? android
                : Normalize(definition.AppleAdUnitId);
#endif
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }
    }

    internal sealed class MaxAdvertisingPendingShow
    {
        public AdvertisingShowRequest Request { get; }
        public MaxAdvertisingPlacement Placement { get; }
        public System.Threading.Tasks.TaskCompletionSource<
            AdvertisingShowResult> Completion { get; }
        public bool RewardEarned { get; set; }

        public MaxAdvertisingPendingShow(
            AdvertisingShowRequest request,
            MaxAdvertisingPlacement placement)
        {
            Request = request;
            Placement = placement;
            Completion = new System.Threading.Tasks.TaskCompletionSource<
                AdvertisingShowResult>(
                    System.Threading.Tasks.TaskCreationOptions
                        .RunContinuationsAsynchronously);
        }
    }
}
