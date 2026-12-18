using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// The receipt contract: Google Play sends the receipt with the Adjust id, device id and Google Advertising ID;
    /// the App Store adds the price, currency, IDFA and IDFV. Both carry <c>test</c>, true only in the
    /// Editor. The server answers <c>{"valid": bool, "error": string}</c>. Field names are the server's.
    /// </summary>
    public sealed class IAPServerReceiptFormat : IIAPServerReportFormat
    {
        private readonly bool _appStore;
        private readonly bool _test;

        public IAPServerReceiptFormat(bool appStore, bool test)
        {
            _appStore = appStore;
            _test = test;
        }

        public string CreateRequest(IAPPurchaseReport report, IAPDeviceIds ids)
        {
            if (report == null || ids == null)
            {
                throw new ArgumentNullException(report == null ? nameof(report) : nameof(ids));
            }

            if (_appStore)
            {
                return JsonUtility.ToJson(new AppStoreRequest
                {
                    Receipt = report.Receipt,
                    PurchasePrice = report.Price,
                    CurrencyCode = string.IsNullOrEmpty(report.CurrencyCode) ? "USD" : report.CurrencyCode,
                    test = _test,
                    adid = ids.AttributionId,
                    deviceId = ids.DeviceId,
                    idfa = ids.AdvertisingId,
                    idfv = ids.VendorId,
                });
            }

            return JsonUtility.ToJson(new GooglePlayRequest
            {
                Receipt = report.Receipt,
                test = _test,
                adid = ids.AttributionId,
                deviceId = ids.DeviceId,
                gpsAdId = string.IsNullOrEmpty(ids.AdvertisingId) ? ids.DeviceId : ids.AdvertisingId,
            });
        }

        /// <summary>The server refuses an empty <c>adid</c>: the report waits until Adjust has one.</summary>
        public string MissingIdOf(IAPDeviceIds ids) =>
            ids == null || string.IsNullOrEmpty(ids.AttributionId) ? "Adjust id (adid)" : null;

        public IAPPurchaseReportOutcome ReadResponse(string body, out string error)
        {
            Response response = null;
            try
            {
                response = JsonUtility.FromJson<Response>(body);
            }
            catch (ArgumentException)
            {
                // Not JSON: handled below as an unreadable answer.
            }

            if (response == null)
            {
                error = "the answer is not readable";
                return IAPPurchaseReportOutcome.Discard;
            }

            error = response.error ?? string.Empty;
            return response.valid ? IAPPurchaseReportOutcome.Sent : IAPPurchaseReportOutcome.Discard;
        }

        // Field names follow the server's JSON, so they keep its casing.
        [Serializable]
        private sealed class GooglePlayRequest
        {
            public string Receipt;
            public bool test;
            public string adid;
            public string deviceId;
            public string gpsAdId;
        }

        [Serializable]
        private sealed class AppStoreRequest
        {
            public string Receipt;
            public double PurchasePrice;
            public string CurrencyCode;
            public bool test;
            public string adid;
            public string deviceId;
            public string idfa;
            public string idfv;
        }

        [Serializable]
        private sealed class Response
        {
            public bool valid;
            public string error;
        }
    }
}
