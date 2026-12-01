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
            Availability = AdUnitId.Length > 0
                ? AdvertisingAvailability.Unknown
                : AdvertisingAvailability.Unavailable;
        }

        internal bool AcceptsLoadCallback(int generation)
        {
            return RetryGeneration == generation && (Definition.IsDisplay
                ? IsCreated && (Availability == AdvertisingAvailability.Loading || Availability == AdvertisingAvailability.Ready)
                : Availability == AdvertisingAvailability.Loading);
        }

        public AdvertisingPlacementSnapshot CreateSnapshot()
        {
            return new AdvertisingPlacementSnapshot(
                Definition.Id,
                Definition.FormatKey,
                Definition.Behavior,
                Availability,
                IsVisible);
        }

        public static string SelectAdUnitId(
            MaxAdvertisingPlacementConfiguration configuration)
        {
            if (configuration == null)
            {
                return string.Empty;
            }

#if UNITY_IOS
            return Normalize(configuration.AppleAdUnitId);
#elif UNITY_ANDROID
            return Normalize(configuration.AndroidAdUnitId);
#else
            string android = Normalize(configuration.AndroidAdUnitId);
            return android.Length > 0
                ? android
                : Normalize(configuration.AppleAdUnitId);
#endif
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }
    }

    internal sealed class MaxAdvertisingPlacementConfiguration
    {
        public string AndroidAdUnitId { get; }
        public string AppleAdUnitId { get; }
        public MaxAdvertisingPlacementOptions Options { get; }

        public MaxAdvertisingPlacementConfiguration(
            string androidAdUnitId,
            string appleAdUnitId,
            MaxAdvertisingPlacementOptions options)
        {
            AndroidAdUnitId = androidAdUnitId ?? string.Empty;
            AppleAdUnitId = appleAdUnitId ?? string.Empty;
            Options = options
                ?? throw new ArgumentNullException(nameof(options));
        }
    }

    internal sealed class MaxAdvertisingPendingShow
    {
        public AdvertisingShowRequest Request { get; }
        public MaxAdvertisingPlacement Placement { get; }
        public System.Threading.Tasks.TaskCompletionSource<
            AdvertisingShowResult> Completion { get; }
        public bool RewardEarned { get; set; }
        public bool DispatchStarted { get; set; }

        internal bool AcceptsCallback(MaxAdvertisingPendingShow receivedOwner, string adUnitId, AdvertisingFormat format)
        {
            return DispatchStarted && ReferenceEquals(this, receivedOwner) &&
                string.Equals(Placement.AdUnitId, adUnitId, StringComparison.Ordinal) && Placement.Definition.Format == format;
        }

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
