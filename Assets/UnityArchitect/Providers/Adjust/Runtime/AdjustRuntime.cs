using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// The app's Adjust session and its whole API. Adjust starts when analytics collection is first allowed, so it
    /// follows the game's consent, and turning collection off disables it. Track calls return false and send nothing
    /// before the start or while off; global parameters and the push token are kept and applied once Adjust runs.
    /// Keeps the latest attribution and answers id queries. Lives as long as the application; call it on Unity's
    /// main thread.
    /// </summary>
    public sealed class AdjustRuntime
    {
        private readonly object _sync = new object();
        private readonly IAdjustSdk _sdk;
        private readonly Dictionary<string, string> _callbackParameters = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _partnerParameters = new Dictionary<string, string>();
        private TaskCompletionSource<string> _adid;
        private string _pushToken;
        private bool _started;
        private bool _enabled;
        private bool _warnedMissingToken;

        public AdjustRuntime(AdjustConfig settings)
            : this(settings, new UnityAdjustSdk())
        {
        }

        internal AdjustRuntime(AdjustConfig settings, IAdjustSdk sdk)
        {
            Settings = settings != null ? settings : throw new ArgumentNullException(nameof(settings));
            _sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
        }

        public AdjustConfig Settings { get; }

        /// <summary>True once Adjust started and while collection is on.</summary>
        public bool IsTracking
        {
            get
            {
                lock (_sync)
                {
                    return _started && _enabled;
                }
            }
        }

        /// <summary>True once Adjust started, whatever the collection state.</summary>
        public bool IsStarted
        {
            get
            {
                lock (_sync)
                {
                    return _started;
                }
            }
        }

        /// <summary>The latest attribution; null until Adjust reports one.</summary>
        public AdjustAttributionInfo Attribution { get; private set; }

        /// <summary>Raised on the main thread when Adjust reports a new attribution.</summary>
        public event Action<AdjustAttributionInfo> AttributionChanged;

        /// <summary>Applies the collection state; the first call that allows collection starts Adjust.</summary>
        public void SetCollectionEnabled(bool enabled)
        {
            if (!Settings.HasAppToken)
            {
                WarnMissingTokenOnce();
                return;
            }

            bool start;
            bool changed;
            lock (_sync)
            {
                start = enabled && !_started;
                changed = _started && _enabled != enabled;
                _started |= start;
                _enabled = enabled;
            }

            if (start)
            {
                _sdk.Start(Settings, OnAttributionChanged);
                ApplyKeptSettings();
                UnityEngine.Debug.Log($"[Adjust] Started ({Settings.Environment}, log {Settings.LogLevel}).");
                PrefetchAdid();
            }
            else if (changed)
            {
                _sdk.SetEnabled(enabled);
            }
        }

        private void WarnMissingTokenOnce()
        {
            if (_warnedMissingToken)
            {
                return;
            }

            _warnedMissingToken = true;
            UnityEngine.Debug.LogWarning(
                $"{Settings.name}: no Adjust app token for this platform, so Adjust stays off.");
        }

        // Asks for the Adjust id as soon as Adjust starts, so it is known before the first purchase report.
        private void PrefetchAdid()
        {
            GetAdidAsync().ContinueWith(task =>
            {
                if (task.Status == TaskStatus.RanToCompletion && !string.IsNullOrEmpty(task.Result))
                {
                    UnityEngine.Debug.Log("[Adjust] Adjust id received.");
                }
            }, TaskScheduler.Default);
        }

        /// <summary>Tracks an Adjust event; false when it was skipped because Adjust is not tracking.</summary>
        public bool TrackEvent(AdjustEventRequest request)
        {
            Require(request, nameof(request));
            return WhenTracking(() => _sdk.TrackEvent(request));
        }

        /// <summary>Tracks the analytics event's mapped Adjust event; false when unmapped or not tracking.</summary>
        public bool TrackMappedEvent(string eventName)
        {
            string token = Settings.TokenOf(eventName);
            return token != null && TrackEvent(new AdjustEventRequest(token));
        }

        /// <summary>Tracks ad revenue; false when it was skipped because Adjust is not tracking.</summary>
        public bool TrackAdRevenue(AdjustAdRevenueRequest request)
        {
            Require(request, nameof(request));
            return WhenTracking(() => _sdk.TrackAdRevenue(request));
        }

        /// <summary>Tells Adjust whether the player consents to measurement (GDPR).</summary>
        public bool TrackMeasurementConsent(bool consent) =>
            WhenTracking(() => _sdk.TrackMeasurementConsent(consent));

        /// <summary>Tells Adjust what it may share with partners.</summary>
        public bool TrackThirdPartySharing(AdjustThirdPartySharingRequest request)
        {
            Require(request, nameof(request));
            return WhenTracking(() => _sdk.TrackThirdPartySharing(request));
        }

        /// <summary>Asks Adjust to erase this player's data (GDPR right to be forgotten); Adjust then stops.</summary>
        public void GdprForgetMe()
        {
            if (!IsStarted)
            {
                throw new InvalidOperationException("Adjust has not started, so it holds no data for this player.");
            }

            _sdk.GdprForgetMe();
        }

        /// <summary>Sets the push token for uninstall and reinstall tracking; applied once Adjust runs.</summary>
        public void SetPushToken(string pushToken)
        {
            lock (_sync)
            {
                _pushToken = pushToken;
            }

            WhenTracking(() => _sdk.SetPushToken(pushToken));
        }

        /// <summary>Adds a callback parameter to every later event and session; kept until removed.</summary>
        public void SetGlobalCallbackParameter(string key, string value) =>
            SetGlobal(_callbackParameters, key, value, _sdk.AddGlobalCallbackParameter);

        public void RemoveGlobalCallbackParameter(string key) =>
            RemoveGlobal(_callbackParameters, key, _sdk.RemoveGlobalCallbackParameter);

        /// <summary>Adds a partner parameter to every later event and session; kept until removed.</summary>
        public void SetGlobalPartnerParameter(string key, string value) =>
            SetGlobal(_partnerParameters, key, value, _sdk.AddGlobalPartnerParameter);

        public void RemoveGlobalPartnerParameter(string key) =>
            RemoveGlobal(_partnerParameters, key, _sdk.RemoveGlobalPartnerParameter);

        /// <summary>The Adjust id once Adjust has one; waits until then, or until cancelled.</summary>
        public Task<string> GetAdidAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<string> adid;
            lock (_sync)
            {
                RequireStartedLocked();
                adid = _adid;
                if (adid == null || (adid.Task.IsCompleted && string.IsNullOrEmpty(adid.Task.Result)))
                {
                    adid = _adid = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _sdk.GetAdid(value => adid.TrySetResult(value));
                }
            }

            return WaitAsync(adid.Task, cancellationToken);
        }

        /// <summary>The device advertising id: IDFA on iOS (needs ATT), Google Advertising ID on Android.</summary>
        public Task<string> GetAdvertisingIdAsync(CancellationToken cancellationToken = default) =>
            AskAsync(_sdk.GetAdvertisingId, cancellationToken);

        /// <summary>The Adjust SDK version, for diagnostics.</summary>
        public Task<string> GetSdkVersionAsync(CancellationToken cancellationToken = default) =>
            AskAsync(_sdk.GetSdkVersion, cancellationToken);

        private Task<string> AskAsync(Action<Action<string>> ask, CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                RequireStartedLocked();
            }

            var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            ask(value => answer.TrySetResult(value));
            return WaitAsync(answer.Task, cancellationToken);
        }

        private bool WhenTracking(Action call)
        {
            if (!IsTracking)
            {
                return false;
            }

            call();
            return true;
        }

        private void SetGlobal(Dictionary<string, string> kept, string key, string value, Action<string, string> add)
        {
            if (string.IsNullOrWhiteSpace(key) || value == null)
            {
                throw new ArgumentException("A global parameter needs a key and a value.");
            }

            lock (_sync)
            {
                kept[key] = value;
            }

            WhenTracking(() => add(key, value));
        }

        private void RemoveGlobal(Dictionary<string, string> kept, string key, Action<string> remove)
        {
            lock (_sync)
            {
                kept.Remove(key);
            }

            WhenTracking(() => remove(key));
        }

        private void ApplyKeptSettings()
        {
            string pushToken;
            KeyValuePair<string, string>[] callbacks;
            KeyValuePair<string, string>[] partners;
            lock (_sync)
            {
                pushToken = _pushToken;
                callbacks = new List<KeyValuePair<string, string>>(_callbackParameters).ToArray();
                partners = new List<KeyValuePair<string, string>>(_partnerParameters).ToArray();
            }

            foreach (KeyValuePair<string, string> parameter in callbacks)
            {
                _sdk.AddGlobalCallbackParameter(parameter.Key, parameter.Value);
            }

            foreach (KeyValuePair<string, string> parameter in partners)
            {
                _sdk.AddGlobalPartnerParameter(parameter.Key, parameter.Value);
            }

            if (!string.IsNullOrEmpty(pushToken))
            {
                _sdk.SetPushToken(pushToken);
            }
        }

        private void RequireStartedLocked()
        {
            if (!_started)
            {
                throw new InvalidOperationException("Adjust has not started: analytics collection is off.");
            }
        }

        private static void Require(object value, string name)
        {
            if (value == null)
            {
                throw new ArgumentNullException(name);
            }
        }

        private static async Task<string> WaitAsync(Task<string> task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
            {
                return await task.ConfigureAwait(false);
            }

            var cancelled = new TaskCompletionSource<string>();
            using (cancellationToken.Register(() => cancelled.TrySetCanceled(cancellationToken)))
            {
                return await (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false)).ConfigureAwait(false);
            }
        }

        private void OnAttributionChanged(AdjustAttributionInfo attribution)
        {
            Attribution = attribution;
            AttributionChanged?.Invoke(attribution);
        }
    }
}
