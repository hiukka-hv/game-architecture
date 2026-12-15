using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>The attribution Adjust reports for this install; any field may be empty.</summary>
    public sealed class AdjustAttributionInfo
    {
        public AdjustAttributionInfo(string network, string campaign, string adgroup, string creative)
        {
            Network = network ?? string.Empty;
            Campaign = campaign ?? string.Empty;
            Adgroup = adgroup ?? string.Empty;
            Creative = creative ?? string.Empty;
        }

        public string Network { get; }
        public string Campaign { get; }
        public string Adgroup { get; }
        public string Creative { get; }
    }

    /// <summary>
    /// An Adjust event: its dashboard token, plus optional revenue, purchase identity and parameters. Callback
    /// parameters reach the game's callback URLs; partner parameters are forwarded to ad networks.
    /// </summary>
    public sealed class AdjustEventRequest
    {
        public AdjustEventRequest(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new ArgumentException("An Adjust event needs its token.", nameof(token));
            }

            Token = token;
        }

        public string Token { get; }
        public double? Revenue { get; private set; }
        public string Currency { get; private set; }
        public string TransactionId { get; set; }
        public string ProductId { get; set; }

        /// <summary>Adjust drops a later event with the same id.</summary>
        public string DeduplicationId { get; set; }

        public string CallbackId { get; set; }
        public IDictionary<string, string> CallbackParameters { get; } = new Dictionary<string, string>();
        public IDictionary<string, string> PartnerParameters { get; } = new Dictionary<string, string>();

        public AdjustEventRequest WithRevenue(double revenue, string currency)
        {
            if (revenue < 0d || string.IsNullOrWhiteSpace(currency))
            {
                throw new ArgumentException("Revenue needs a non-negative amount and a currency code.");
            }

            Revenue = revenue;
            Currency = currency;
            return this;
        }
    }

    /// <summary>Ad revenue from a source Adjust knows, such as applovin_max_sdk or admob_sdk.</summary>
    public sealed class AdjustAdRevenueRequest
    {
        public AdjustAdRevenueRequest(string source, double revenue, string currency)
        {
            if (string.IsNullOrWhiteSpace(source) || revenue < 0d || string.IsNullOrWhiteSpace(currency))
            {
                throw new ArgumentException("Ad revenue needs a source, a non-negative amount and a currency.");
            }

            Source = source;
            Revenue = revenue;
            Currency = currency;
        }

        public string Source { get; }
        public double Revenue { get; }
        public string Currency { get; }
        public string Network { get; set; }
        public string Unit { get; set; }
        public string Placement { get; set; }
        public int? ImpressionsCount { get; set; }
    }

    /// <summary>
    /// What the player allows Adjust to share with partners. <see cref="Enabled"/> null leaves the overall switch
    /// unchanged; granular options and partner settings follow the Adjust documentation for each partner.
    /// </summary>
    public sealed class AdjustThirdPartySharingRequest
    {
        public AdjustThirdPartySharingRequest(bool? enabled)
        {
            Enabled = enabled;
        }

        public bool? Enabled { get; }
        public IList<(string Partner, string Key, string Value)> GranularOptions { get; } =
            new List<(string, string, string)>();
        public IList<(string Partner, string Key, bool Value)> PartnerSharingSettings { get; } =
            new List<(string, string, bool)>();
    }

    /// <summary>
    /// The calls the integration makes on the Adjust SDK, so tests can replace it: the SDK itself does nothing in the
    /// Editor. Called on Unity's main thread; callbacks arrive on it too.
    /// </summary>
    internal interface IAdjustSdk
    {
        void Start(AdjustSettings settings, Action<AdjustAttributionInfo> attributionChanged);
        void SetEnabled(bool enabled);
        void TrackEvent(AdjustEventRequest request);
        void TrackAdRevenue(AdjustAdRevenueRequest request);
        void TrackMeasurementConsent(bool consent);
        void TrackThirdPartySharing(AdjustThirdPartySharingRequest request);
        void GdprForgetMe();
        void SetPushToken(string pushToken);
        void AddGlobalCallbackParameter(string key, string value);
        void RemoveGlobalCallbackParameter(string key);
        void AddGlobalPartnerParameter(string key, string value);
        void RemoveGlobalPartnerParameter(string key);
        void GetAdid(Action<string> callback);
        void GetAdvertisingId(Action<string> callback);
        void GetSdkVersion(Action<string> callback);
    }
}
