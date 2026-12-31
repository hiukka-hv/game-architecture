using System;
using System.Collections.Generic;
using AdjustSdk;
using UnityEngine;
using AdjustApi = AdjustSdk.Adjust;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// The real Adjust SDK (5.8). It only acts on Android and iOS devices. Every call runs on Unity's main thread:
    /// a call from another thread, such as analytics starting providers after an await, is queued on the SDK's own
    /// dispatcher. A call that fails is logged as an error instead of being lost.
    /// </summary>
    internal sealed class UnityAdjustSdk : IAdjustSdk
    {
        private static int _mainThreadId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void CaptureMainThread() =>
            _mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;

        private static void OnMain(string call, Action action)
        {
            void Run()
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[Adjust] {call} failed: {exception}");
                }
            }

            if (_mainThreadId == 0 || System.Threading.Thread.CurrentThread.ManagedThreadId == _mainThreadId)
            {
                Run();
            }
            else
            {
                AdjustThreadDispatcher.RunOnMainThread(Run);
            }
        }

        public void Start(AdjustConfig settings, Action<AdjustAttributionInfo> attributionChanged)
        {
            var config = new AdjustSdk.AdjustConfig(settings.AppToken, settings.Environment == AdjustBuildEnvironment.Production
                ? AdjustEnvironment.Production
                : AdjustEnvironment.Sandbox)
            {
                LogLevel = ToSdk(settings.LogLevel),
                AttributionChangedDelegate = attribution => attributionChanged(new AdjustAttributionInfo(
                    attribution?.Network, attribution?.Campaign, attribution?.Adgroup, attribution?.Creative)),
            };

            if (settings.AttConsentWaitingSeconds > 0)
            {
                config.AttConsentWaitingInterval = settings.AttConsentWaitingSeconds;
            }

            OnMain("InitSdk", () => AdjustApi.InitSdk(config));
        }

        public void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                OnMain("Enable", () => AdjustApi.Enable());
            }
            else
            {
                OnMain("Disable", () => AdjustApi.Disable());
            }
        }

        public static void RequestTrackingPermission(Action<int> callback) =>
            OnMain("RequestAppTrackingAuthorization", () => AdjustApi.RequestAppTrackingAuthorization(callback));

        public void TrackEvent(AdjustEventRequest request)
        {
            var adjustEvent = new AdjustEvent(request.Token)
            {
                TransactionId = request.TransactionId,
                ProductId = request.ProductId,
                DeduplicationId = request.DeduplicationId,
                CallbackId = request.CallbackId,
            };

            if (request.Revenue.HasValue)
            {
                adjustEvent.SetRevenue(request.Revenue.Value, request.Currency);
            }

            foreach (KeyValuePair<string, string> parameter in request.CallbackParameters)
            {
                adjustEvent.AddCallbackParameter(parameter.Key, parameter.Value);
            }

            foreach (KeyValuePair<string, string> parameter in request.PartnerParameters)
            {
                adjustEvent.AddPartnerParameter(parameter.Key, parameter.Value);
            }

            OnMain("TrackEvent", () => AdjustApi.TrackEvent(adjustEvent));
        }

        public void TrackAdRevenue(AdjustAdRevenueRequest request)
        {
            var adRevenue = new AdjustAdRevenue(request.Source)
            {
                AdRevenueNetwork = request.Network,
                AdRevenueUnit = request.Unit,
                AdRevenuePlacement = request.Placement,
                AdImpressionsCount = request.ImpressionsCount,
            };
            adRevenue.SetRevenue(request.Revenue, request.Currency);
            OnMain("TrackAdRevenue", () => AdjustApi.TrackAdRevenue(adRevenue));
        }

        public void TrackMeasurementConsent(bool consent) =>
            OnMain("TrackMeasurementConsent", () => AdjustApi.TrackMeasurementConsent(consent));

        public void TrackThirdPartySharing(AdjustThirdPartySharingRequest request)
        {
            var sharing = new AdjustThirdPartySharing(request.Enabled);
            foreach ((string partner, string key, string value) in request.GranularOptions)
            {
                sharing.AddGranularOption(partner, key, value);
            }

            foreach ((string partner, string key, bool value) in request.PartnerSharingSettings)
            {
                sharing.AddPartnerSharingSetting(partner, key, value);
            }

            OnMain("TrackThirdPartySharing", () => AdjustApi.TrackThirdPartySharing(sharing));
        }

        public void GdprForgetMe() => OnMain("GdprForgetMe", () => AdjustApi.GdprForgetMe());

        public void SetPushToken(string pushToken) => OnMain("SetPushToken", () => AdjustApi.SetPushToken(pushToken));

        public void AddGlobalCallbackParameter(string key, string value) =>
            OnMain("AddGlobalCallbackParameter", () => AdjustApi.AddGlobalCallbackParameter(key, value));

        public void RemoveGlobalCallbackParameter(string key) =>
            OnMain("RemoveGlobalCallbackParameter", () => AdjustApi.RemoveGlobalCallbackParameter(key));

        public void AddGlobalPartnerParameter(string key, string value) =>
            OnMain("AddGlobalPartnerParameter", () => AdjustApi.AddGlobalPartnerParameter(key, value));

        public void RemoveGlobalPartnerParameter(string key) =>
            OnMain("RemoveGlobalPartnerParameter", () => AdjustApi.RemoveGlobalPartnerParameter(key));

        public void GetAdid(Action<string> callback) => OnMain("GetAdid", () => AdjustApi.GetAdid(callback));

        public void GetAdvertisingId(Action<string> callback)
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                OnMain("GetIdfa", () => AdjustApi.GetIdfa(callback));
            }
            else
            {
                OnMain("GetGoogleAdId", () => AdjustApi.GetGoogleAdId(callback));
            }
        }

        public void GetSdkVersion(Action<string> callback) =>
            OnMain("GetSdkVersion", () => AdjustApi.GetSdkVersion(callback));

        private static AdjustLogLevel ToSdk(AdjustSdkLogLevel level)
        {
            switch (level)
            {
                case AdjustSdkLogLevel.Verbose: return AdjustLogLevel.Verbose;
                case AdjustSdkLogLevel.Debug: return AdjustLogLevel.Debug;
                case AdjustSdkLogLevel.Info: return AdjustLogLevel.Info;
                case AdjustSdkLogLevel.Warn: return AdjustLogLevel.Warn;
                case AdjustSdkLogLevel.Error: return AdjustLogLevel.Error;
                default: return AdjustLogLevel.Suppress;
            }
        }
    }
}
